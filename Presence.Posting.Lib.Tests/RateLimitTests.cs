using System.Net;
using System.Text.Json;
using Presence.Posting.Lib.Connections.AT;
using Presence.Posting.Lib.Connections.Discord;
using Presence.Posting.Lib.Connections.Mastodon;
using Presence.Posting.Lib.Connections.Slack;
using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Networks.AT;
using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Tests;

namespace Presence.Posting.Lib.Tests;

[TestClass]
[TestCategory("Unit")]
public class RateLimitTests
{
    private static readonly TimeSpan Second = TimeSpan.FromSeconds(1);

    private static CommonPost CreatePost(params CommonPostImage[] images)
        => new(0, ATThreadComposer.AtPostRenderRules) { Message = [new SocialSnippet("Hello")], Images = images };

    [TestMethod]
    public async Task Bluesky_WaitsOnlyBetweenPosts()
    {
        var time = new InstantTime();
        await using var connection = new ATConnection(ATConnectionTests.CreateFakeATAccount(), ATConnectionTests.CreateFakeATServer()) { Time = time };

        await connection.ConnectAsync();
        await connection.PostAsync(CreatePost());
        Assert.IsEmpty(time.Waits, "Nothing should wait before the first post");

        await connection.PostAsync([CreatePost(), CreatePost()]);
        Assert.AreSequenceEqual([Second, Second], time.Waits);
    }

    [TestMethod]
    public async Task Slack_WaitsOnlyBetweenPosts()
    {
        using var server = new LocalServer();
        var time = new InstantTime();
        var account = new SlackWebhookAccount("TEST", new Dictionary<NetworkCredentialType, string?> { [NetworkCredentialType.IncomingWebhookUrl] = $"{server.Url}/webhook" });
        await using var connection = new SlackWebhookConnection(account) { Time = time };

        await connection.ConnectAsync();
        await connection.PostAsync([CreatePost(), CreatePost()]);

        Assert.AreSequenceEqual([Second], time.Waits);
    }

    [TestMethod]
    public async Task SlackApp_WaitsOnlyBetweenPosts()
    {
        var time = new InstantTime();
        await using var connection = new SlackConnection(SlackAppConnectionTests.CreateFakeAccount(), SlackAppConnectionTests.CreateFakeServer()) { Time = time };

        await connection.ConnectAsync();
        var posted = await connection.PostAsync([CreatePost(), CreatePost()]);

        Assert.IsTrue(posted.All(post => post.Link != null));
        Assert.AreSequenceEqual([Second], time.Waits, "Finding each post's link shouldn't wait");
    }

    [TestMethod]
    public async Task Mastodon_WaitsOnlyBetweenPosts()
    {
        var time = new InstantTime();
        await using var connection = new MastodonConnection(MastodonConnectionTests.CreateFakeAccount(), MastodonConnectionTests.CreateFakeServer()) { Time = time };

        await connection.ConnectAsync();
        await connection.PostAsync([CreatePost(), CreatePost()]);

        Assert.AreSequenceEqual([Second], time.Waits);
    }

    [TestMethod]
    public async Task Discord_WaitsOnlyBetweenPosts()
    {
        var time = new InstantTime();
        await using var connection = new DiscordWebhookConnection(DiscordWebhookConnectionTests.CreateFakeAccount(), DiscordWebhookConnectionTests.CreateFakeServer()) { Time = time };

        await connection.ConnectAsync();
        await connection.PostAsync([CreatePost(), CreatePost()]);

        Assert.AreSequenceEqual([Second], time.Waits);
    }

    [TestMethod]
    [DataRow(400, new[] { 600 })]
    [DataRow(1000, new int[0])]
    public async Task TimeThatHasPassed_IsNotWaitedForAgain(int passed, int[] expectedWaits)
    {
        var time = new InstantTime();
        await using var connection = new ATConnection(ATConnectionTests.CreateFakeATAccount(), ATConnectionTests.CreateFakeATServer()) { Time = time };
        await connection.ConnectAsync();

        await connection.PostAsync(CreatePost());
        time.Pass(TimeSpan.FromMilliseconds(passed));
        await connection.PostAsync(CreatePost());

        Assert.AreSequenceEqual(expectedWaits, time.Waits.Select(wait => (int)wait.TotalMilliseconds).ToList());
    }

    [TestMethod]
    public async Task Images_AreUploadedInTurn_AndKeepTheirOrder()
    {
        using var site = new LocalServer();
        var time = new InstantTime();
        var uploads = 0;
        var server = new FakeServer(request => (HttpStatusCode.OK, request.Url.Split('.').Last() switch
        {
            "createSession" => """{"accessJwt":"access","refreshJwt":"refresh","handle":"test.example","did":"did:plc:test"}""",
            "uploadBlob" => $$"""{"blob":{"number": {{++uploads}} } }""",
            _ => """{"uri":"at://did:plc:test/app.bsky.feed.post/key","cid":"cid"}"""
        }));
        await using var connection = new ATConnection(ATConnectionTests.CreateFakeATAccount(), server) { Time = time };
        await connection.ConnectAsync();

        var images = Enumerable.Range(1, 4).Select(i => new CommonPostImage { SourceUrl = $"{site.Url}/picture", AltText = $"{i}" }).ToArray();
        await connection.PostAsync(CreatePost(images));

        // Three waits between the four uploads, and one before the post
        Assert.AreSequenceEqual([Second, Second, Second, Second], time.Waits);
        var sent = server.Requests.Last().Json.GetProperty("record").GetProperty("embed").GetProperty("images").EnumerateArray().ToList();
        Assert.AreSequenceEqual(["1", "2", "3", "4"], sent.Select(image => image.GetProperty("alt").GetString()).ToList());
        Assert.AreSequenceEqual([1, 2, 3, 4], sent.Select(image => image.GetProperty("image").GetProperty("number").GetInt32()).ToList());
    }
}
