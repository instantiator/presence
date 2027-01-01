using System.Net;
using Presence.Posting.Lib.Connections;
using Presence.Posting.Lib.Connections.Discord;
using Presence.SocialFormat.Lib.Networks.Discord;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Tests;

/// <summary>Posting through a webhook that belongs to a forum, where each thread needs a title.</summary>
[TestClass]
[TestCategory("Unit")]
public class DiscordForumTests
{
    private const string Webhook = "https://discord.example/api/webhooks/123/secret-token";
    private const string IsAForum = "Webhooks posted to forum channels must have a thread_name or thread_id";
    private const string IsNotAForum = "Webhooks can only create threads in forum channels";

    /// <summary>
    /// A webhook that belongs to a forum or a text channel, and refuses what Discord does.
    ///
    /// It numbers its messages and forum posts from 1.
    /// </summary>
    private static FakeServer CreateServer(bool isForum)
    {
        var messages = 0;
        var forumPosts = 0;
        return new FakeServer(request =>
        {
            if (request.Method != "POST") { return (HttpStatusCode.OK, """{"guild_id":"server"}"""); }

            var hasTitle = request.Json.TryGetProperty("thread_name", out _);
            var threadId = request.Url.Split("thread_id=").Skip(1).SingleOrDefault();
            if (isForum && !hasTitle && threadId == null) { return Refusal(220001, IsAForum); }
            if (!isForum && hasTitle) { return Refusal(220003, IsNotAForum); }

            var channel = isForum ? threadId ?? $"forum-post{++forumPosts}" : "channel";
            return (HttpStatusCode.OK, $$"""{"id":"message{{++messages}}","channel_id":"{{channel}}"}""");
        });
    }

    private static (HttpStatusCode, string) Refusal(int code, string reason) => (HttpStatusCode.BadRequest, $$"""{"message":"{{reason}}","code":{{code}}}""");

    private static async Task<DiscordWebhookConnection> ConnectAsync(FakeServer server, string? forum = null)
    {
        var connection = new DiscordWebhookConnection(DiscordWebhookConnectionTests.CreateFakeAccount(Webhook, forum), server) { Time = new InstantTime() };
        Assert.IsTrue(await connection.ConnectAsync());
        return connection;
    }

    private static CommonPost CreatePost(string text, string? title = null, params CommonPostImage[] images)
        => new(0, DiscordThreadComposer.DiscordPostRenderRules) { Title = title, Message = [new SocialSnippet(text)], Images = images };

    private static CommonPost[] CreateThread() => [CreatePost("one", "The title"), CreatePost("two"), CreatePost("three")];

    /// <summary>Each message sent, as <c>text, [title], thread_id</c>. Those it doesn't have are left out.</summary>
    private static List<string> MessagesSentTo(FakeServer server) => server.Requests
        .Where(request => request.Method == "POST")
        .Select(request => request.Json.GetProperty("content").GetString()
            + (request.Json.TryGetProperty("thread_name", out var title) ? $" [{title}]" : "")
            + request.Url[$"{Webhook}?wait=true".Length..])
        .ToList();

    [TestMethod]
    [DataRow(null, "one", "one [The title]", "two&thread_id=forum-post1", "three&thread_id=forum-post1")]
    [DataRow(" ", "one", "one [The title]", "two&thread_id=forum-post1", "three&thread_id=forum-post1")]
    [DataRow("true", "one [The title]", "two&thread_id=forum-post1", "three&thread_id=forum-post1")]
    [DataRow("TRUE", "one [The title]", "two&thread_id=forum-post1", "three&thread_id=forum-post1")]
    public async Task Forum_GetsOneForumPost_WithTheThreadInsideIt(string? setting, params string[] expected)
    {
        var server = CreateServer(isForum: true);
        await using var connection = await ConnectAsync(server, setting);

        var posted = await connection.PostAsync(CreateThread());

        Assert.AreSequenceEqual(expected, MessagesSentTo(server));
        Assert.AreSequenceEqual(["message1", "message2", "message3"], posted.Select(post => post.NetworkReferences["id"]));
        Assert.IsTrue(posted.All(post => post.NetworkReferences["thread_id"] == "forum-post1"));
        Assert.AreEqual("https://discord.com/channels/server/forum-post1/message2", posted.ElementAt(1).Link);
    }

    [TestMethod]
    [DataRow(null)]
    [DataRow("false")]
    public async Task TextChannel_NeverGetsATitle(string? setting)
    {
        var server = CreateServer(isForum: false);
        await using var connection = await ConnectAsync(server, setting);

        var posted = await connection.PostAsync(CreateThread());

        Assert.AreSequenceEqual(["one", "two", "three"], MessagesSentTo(server));
        Assert.IsTrue(posted.All(post => post.NetworkReferences["thread_id"] == null));
    }

    [TestMethod]
    public async Task EachThread_StartsItsOwnForumPost()
    {
        var server = CreateServer(isForum: true);
        await using var connection = await ConnectAsync(server, "true");

        await connection.PostAsync(CreateThread());
        var second = await connection.PostAsync(CreateThread());

        Assert.IsTrue(second.All(post => post.NetworkReferences["thread_id"] == "forum-post2"));
    }

    [TestMethod]
    [DataRow(false, "true", "This webhook doesn't belong to a forum. Change TEST4_DiscordWebhook_Forum to false, or remove it.")]
    [DataRow(true, "false", "This webhook belongs to a forum. Change TEST4_DiscordWebhook_Forum to true, or remove it.")]
    public async Task WrongSetting_IsNamed_AndNotTriedTheOtherWay(bool isForum, string setting, string expected)
    {
        var server = CreateServer(isForum);
        await using var connection = await ConnectAsync(server, setting);

        var error = await Assert.ThrowsExactlyAsync<ThreadPostingException>(() => connection.PostAsync(CreateThread()));

        Assert.AreEqual($"Posting stopped after 0 of 3 posts: {expected}", error.Message);
        Assert.DoesNotContain("secret-token", error.ToString());
        Assert.HasCount(1, MessagesSentTo(server));
    }

    [TestMethod]
    [DataRow("yes")]
    [DataRow("1")]
    public async Task UnknownSetting_IsRefused_BeforeAnythingIsSent(string setting)
    {
        var server = CreateServer(isForum: true);

        var error = await Assert.ThrowsExactlyAsync<ArgumentException>(() => ConnectAsync(server, setting));

        Assert.AreEqual("TEST4_DiscordWebhook_Forum isn't valid. Use one of: true, false", error.Message);
        Assert.IsEmpty(server.Requests);
    }

    [TestMethod]
    public async Task OtherRefusals_AreNotTriedAgain()
    {
        var server = new FakeServer(request => request.Method == "GET"
            ? (HttpStatusCode.OK, """{"guild_id":"server"}""")
            : Refusal(40067, "A tag is required to create a forum post in this channel"));
        await using var connection = await ConnectAsync(server);

        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.PostAsync(CreatePost("one", "The title")));

        Assert.AreEqual("Discord refused: 400 A tag is required to create a forum post in this channel", error.Message);
        Assert.HasCount(1, MessagesSentTo(server));
    }

    [TestMethod]
    public async Task PostWithoutATitle_IsExplained()
    {
        await using var connection = await ConnectAsync(CreateServer(isForum: true));

        var error = await Assert.ThrowsExactlyAsync<ArgumentException>(() => connection.PostAsync(CreatePost("one")));

        Assert.StartsWith("The title of a post that starts a thread in a forum cannot be empty", error.Message);
    }

    [TestMethod]
    public async Task Delete_SaysWhichForumPostTheMessageIsIn()
    {
        var server = CreateServer(isForum: true);
        await using var connection = await ConnectAsync(server);
        var posted = await connection.PostAsync(CreatePost("one", "The title"));

        Assert.IsTrue(await connection.DeletePostAsync(posted));

        Assert.AreEqual($"DELETE {Webhook}/messages/message1?thread_id=forum-post1", $"{server.Requests.Last().Method} {server.Requests.Last().Url}");
    }

    /// <summary>Discord could check the images or the title first. Either way, only what was wrong is changed.</summary>
    [TestMethod]
    [DataRow(null, true, "one+image", "one", "one [The title]")]
    [DataRow(null, false, "one+image", "one+image [The title]", "one [The title]")]
    [DataRow("true", true, "one+image [The title]", "one [The title]")]
    public async Task RefusedImages_AreLeftOut_AndTheForumPostKeepsItsTitle(string? setting, bool imagesFirst, params string[] expected)
    {
        var sent = new List<string>();
        var server = new FakeServer(request =>
        {
            if (request.Method != "POST") { return (HttpStatusCode.OK, """{"guild_id":"server"}"""); }

            var hasImage = request.ContentType == "multipart/form-data";
            var json = hasImage ? DiscordWebhookConnectionTests.ReadJson(request) : request.Json;
            var hasTitle = json.TryGetProperty("thread_name", out var title);
            var isReply = request.Url.Contains("thread_id=");
            sent.Add(json.GetProperty("content").GetString() + (hasImage ? "+image" : "") + (hasTitle ? $" [{title}]" : "") + request.Url[$"{Webhook}?wait=true".Length..]);

            var needsTitle = !hasTitle && !isReply;
            if (hasImage && (imagesFirst || !needsTitle)) { return (HttpStatusCode.RequestEntityTooLarge, "<html></html>"); }
            return needsTitle ? Refusal(220001, IsAForum) : (HttpStatusCode.OK, """{"id":"message","channel_id":"forum-post1"}""");
        });
        var account = DiscordWebhookConnectionTests.CreateFakeAccount(Webhook, setting, ifImageRefused: "skip");
        await using var connection = new DiscordWebhookConnection(account, server) { Time = new InstantTime() };
        await connection.ConnectAsync();
        var image = new CommonPostImage { SourceUrl = "file:///SampleData/icon.png", AltText = "alt text" };

        var posted = await connection.PostAsync([CreatePost("one", "The title", image), CreatePost("two", null, image)]);

        Assert.AreSequenceEqual([.. expected, "two+image&thread_id=forum-post1", "two&thread_id=forum-post1"], sent);
        Assert.IsTrue(posted.All(post => post.NetworkReferences["thread_id"] == "forum-post1" && post.Notifications.Count() == 1));
    }
}
