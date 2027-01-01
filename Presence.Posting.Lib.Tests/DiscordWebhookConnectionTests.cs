using System.Net;
using System.Security.Authentication;
using System.Text;
using System.Text.Json;
using Presence.Posting.Lib.Connections;
using Presence.Posting.Lib.Connections.Discord;
using Presence.Posting.Lib.Connections.Mastodon;
using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Networks.Discord;
using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Tests;

namespace Presence.Posting.Lib.Tests;

[TestClass]
[TestCategory("Unit")]
public class DiscordWebhookConnectionTests
{
    private const string Token = "secret-token";
    private const string Webhook = $"https://discord.example/api/webhooks/123/{Token}";
    private const string Icon = "file:///SampleData/icon.png";

    internal static DiscordWebhookAccount CreateFakeAccount(string webhook = Webhook, string? forum = null, string? silent = null, string? ifImageRefused = null) => new("TEST4", new Dictionary<NetworkCredentialType, string?>
    {
        [NetworkCredentialType.IncomingWebhookUrl] = webhook,
        [NetworkCredentialType.Forum] = forum,
        [NetworkCredentialType.Silent] = silent,
        [NetworkCredentialType.IfImageRefused] = ifImageRefused
    });

    /// <summary>A webhook that accepts everything, and numbers its messages from 1.</summary>
    internal static FakeServer CreateFakeServer()
    {
        var messages = 0;
        return new FakeServer(request => request.Method switch
        {
            "GET" => (HttpStatusCode.OK, """{"id":"123","guild_id":"server"}"""),
            "POST" => (HttpStatusCode.OK, $$"""{"id":"message{{++messages}}","channel_id":"channel"}"""),
            _ => (HttpStatusCode.NoContent, "")
        });
    }

    /// <summary>Accepts the webhook, then gives these answers in turn, repeating the last.</summary>
    private static FakeServer CreateServerThatAnswers(params (HttpStatusCode, string)[] answers)
    {
        var next = 0;
        return new FakeServer(request => request.Method == "GET" ? (HttpStatusCode.OK, """{"guild_id":"server"}""") : answers[Math.Min(next++, answers.Length - 1)]);
    }

    private static async Task<DiscordWebhookConnection> ConnectAsync(FakeServer server, InstantTime? time = null, string? ifImageRefused = null)
    {
        var connection = new DiscordWebhookConnection(CreateFakeAccount(ifImageRefused: ifImageRefused), server) { Time = time ?? new InstantTime() };
        Assert.IsTrue(await connection.ConnectAsync());
        return connection;
    }

    private static CommonPost CreatePost(string text = "Hello", params CommonPostImage[] images)
        => new(0, DiscordThreadComposer.DiscordPostRenderRules) { Message = [new SocialSnippet(text)], Images = images };

    private static CommonPostImage CreateImage(string altText = "alt text", string address = Icon) => new() { SourceUrl = address, AltText = altText };

    private static List<SentRequest> PostsSentTo(FakeServer server) => server.Requests.Where(r => r.Method == "POST").ToList();

    /// <summary>The JSON part of a message that has images.</summary>
    internal static JsonElement ReadJson(SentRequest request)
    {
        var body = Encoding.UTF8.GetString(request.Body);
        var start = body.IndexOf('{', StringComparison.Ordinal);
        return JsonSerializer.Deserialize<JsonElement>(body[start..body.IndexOf("\r\n", start, StringComparison.Ordinal)]);
    }

    [TestMethod]
    [DataRow(Webhook)]
    [DataRow(Webhook + "/")]
    [DataRow("https://discord.example/api/v10/webhooks/123/" + Token)]
    public async Task Connect_ChecksTheWebhook(string webhook)
    {
        var server = CreateFakeServer();
        await using var connection = new DiscordWebhookConnection(CreateFakeAccount(webhook), server);

        Assert.IsTrue(await connection.ConnectAsync());

        Assert.AreEqual($"GET {webhook.TrimEnd('/')}", $"{server.Requests.Single().Method} {server.Requests.Single().Url}");
        await connection.DisconnectAsync();
        Assert.IsFalse(connection.Connected);
    }

    [TestMethod]
    [DataRow(401)]
    [DataRow(404)]
    public async Task Connect_WithADeletedWebhook_SaysWhatToDo(int status)
    {
        var server = new FakeServer(_ => ((HttpStatusCode)status, """{"message":"Unknown Webhook","code":10015}"""));
        await using var connection = new DiscordWebhookConnection(CreateFakeAccount(), server);

        var error = await Assert.ThrowsExactlyAsync<AuthenticationException>(() => connection.ConnectAsync());

        Assert.AreEqual("Discord doesn't recognise this webhook. Copy its address again, or create a new one if it was deleted.", error.Message);
        Assert.DoesNotContain(Token, error.ToString());
        Assert.IsFalse(connection.Connected);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => connection.PostAsync(CreatePost()));
    }

    [TestMethod]
    [DataRow("https://hooks.slack.com/services/XXX/YYY/" + Token)]
    [DataRow(Webhook + "/slack")]
    [DataRow(Webhook + "?thread_id=456")]
    [DataRow("http://discord.example/api/webhooks/123/" + Token)]
    [DataRow(Token)]
    public async Task Connect_WithAnotherAddress_IsRefused(string webhook)
    {
        var server = CreateFakeServer();
        await using var connection = new DiscordWebhookConnection(CreateFakeAccount(webhook), server);

        var error = await Assert.ThrowsExactlyAsync<ArgumentException>(() => connection.ConnectAsync());

        Assert.AreEqual("Invalid credential: IncomingWebhookUrl. It should be the address copied from Discord, eg. https://discord.com/api/webhooks/<id>/<token>", error.Message);
        Assert.IsEmpty(server.Requests);
    }

    [TestMethod]
    public async Task Connect_ToAnotherSite_IsExplained()
    {
        await using var connection = new DiscordWebhookConnection(CreateFakeAccount(), new FakeServer(_ => (HttpStatusCode.OK, "<html></html>")));

        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.ConnectAsync());

        Assert.AreEqual("The webhook's address didn't answer as Discord does. Copy it again from Discord.", error.Message);
    }

    [TestMethod]
    public async Task Post_SendsItsText_AndNotifiesNobody()
    {
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);

        await connection.PostAsync(CreatePost("Hello @everyone"));

        var request = PostsSentTo(server).Single();
        Assert.AreEqual($"{Webhook}?wait=true", request.Url);
        Assert.AreEqual("""{"content":"Hello @everyone","allowed_mentions":{"parse":[]}}""", Encoding.UTF8.GetString(request.Body));
    }

    /// <summary>4096 is what Discord's documentation calls SUPPRESS_NOTIFICATIONS.</summary>
    [TestMethod]
    [DataRow("true", 4096)]
    [DataRow("True", 4096)]
    [DataRow("FALSE", null)]
    [DataRow(" ", null)]
    [DataRow(null, null)]
    public async Task SilentPost_HasTheFlag(string? setting, int? expected)
    {
        var server = CreateFakeServer();
        await using var connection = new DiscordWebhookConnection(CreateFakeAccount(silent: setting), server) { Time = new InstantTime() };
        await connection.ConnectAsync();

        await connection.PostAsync([CreatePost("one"), CreatePost("two")]);

        Assert.AreSequenceEqual([expected, expected], PostsSentTo(server).Select(post => post.Json.TryGetProperty("flags", out var flags) ? flags.GetInt32() : (int?)null));
    }

    [TestMethod]
    public async Task Post_ReturnsItsIdAndLink()
    {
        await using var connection = await ConnectAsync(CreateFakeServer());

        var post = await connection.PostAsync(CreatePost());

        Assert.AreEqual("message1", post.NetworkReferences["id"]);
        Assert.AreEqual("https://discord.com/channels/server/channel/message1", post.Link);
        Assert.AreEqual(post.Link, post.NetworkReferences["link"]);
    }

    [TestMethod]
    public async Task Thread_IsSentInOrder()
    {
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);

        await connection.PostAsync([CreatePost("one"), CreatePost("two"), CreatePost("three")]);

        Assert.AreSequenceEqual(["one", "two", "three"], PostsSentTo(server).Select(r => r.Json.GetProperty("content").GetString()).ToList());
    }

    [TestMethod]
    public async Task Delete_AsksForThatMessage()
    {
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);

        Assert.IsTrue(await connection.DeletePostAsync(new DiscordWebhookPostReference("456")));

        Assert.AreEqual($"DELETE {Webhook}/messages/456", $"{server.Requests.Last().Method} {server.Requests.Last().Url}");
    }

    [TestMethod]
    public async Task Delete_OfAnotherNetworksPost_IsRefused()
    {
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => connection.DeletePostAsync(new MastodonPostReference("456")));

        Assert.HasCount(1, server.Requests);
    }

    [TestMethod]
    [DataRow(400, """{"message":"Invalid Form Body","code":50035,"errors":{"content":"Too long"}}""", """Discord refused: 400 Invalid Form Body {"content":"Too long"}""")]
    [DataRow(400, """{"message":"No secret-token here"}""", "Discord refused: 400 No (webhook) here")]
    [DataRow(502, "<html>" + Webhook + "</html>", "Discord refused: 502 Bad Gateway")]
    public async Task FailedPost_GivesDiscordsReason_WithoutTheWebhookAddress(int status, string body, string expected)
    {
        await using var connection = await ConnectAsync(CreateServerThatAnswers(((HttpStatusCode)status, body)));

        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.PostAsync(CreatePost()));

        Assert.AreEqual(expected, error.Message);
        Assert.AreEqual((HttpStatusCode)status, error.StatusCode);
    }

    /// <summary>Uses a real connection, as the message comes from .NET.</summary>
    [TestMethod]
    public async Task UnreachableDiscord_HidesTheWebhookAddress()
    {
        await using var connection = new DiscordWebhookConnection(CreateFakeAccount($"https://127.0.0.1:1/api/webhooks/123/{Token}"));

        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.ConnectAsync());

        Assert.DoesNotContain(Token, error.ToString());
    }

    [TestMethod]
    public async Task PostBeforeConnecting_IsExplained()
    {
        await using var connection = new DiscordWebhookConnection(CreateFakeAccount());

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => connection.PostAsync(CreatePost()));
    }

    /// <summary>The second image's address has no extension, so its name comes from its type.</summary>
    [TestMethod]
    public async Task Images_AreAttachedInOrder_WithTheirAltText()
    {
        using var site = new LocalServer();
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);
        CommonPostImage[] images = [CreateImage("the first – 😀"), CreateImage("the second", $"{site.Url}/picture")];

        await connection.PostAsync(CreatePost("Hello", images));

        var request = PostsSentTo(server).Single();
        Assert.AreEqual("multipart/form-data", request.ContentType);
        var body = Encoding.UTF8.GetString(request.Body);
        Assert.Contains("""name="files[0]"; filename=image0.png""", body);
        Assert.Contains("""name="files[1]"; filename=image1.png""", body);
        var json = ReadJson(request);
        Assert.AreEqual("Hello", json.GetProperty("content").GetString());
        var attachments = json.GetProperty("attachments").EnumerateArray().Select(a => $"{a.GetProperty("id")}: {a.GetProperty("description")}").ToList();
        Assert.AreSequenceEqual(["0: the first – 😀", "1: the second"], attachments);
        Assert.IsTrue(images.All(image => image.Uploaded));
    }

    /// <summary>Discord goes by the name's extension, so it has to be right even if the image's site doesn't say what type it is.</summary>
    [TestMethod]
    [DataRow("/picture", "image0.png")]
    [DataRow("/photo.PNG", "image0.png")]
    [DataRow("/drawing", "image0.svg")]
    public async Task Image_IsNamedByItsType(string path, string expectedName)
    {
        using var site = new LocalServer();
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);

        await connection.PostAsync(CreatePost("Hello", CreateImage(address: site.Url + path)));

        Assert.Contains($"filename={expectedName};", Encoding.UTF8.GetString(PostsSentTo(server).Single().Body));
    }

    [TestMethod]
    public async Task PostWithOnlyAnImage_HasNoContent()
    {
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);

        await connection.PostAsync(CreatePost("", CreateImage()));

        Assert.IsFalse(ReadJson(PostsSentTo(server).Single()).TryGetProperty("content", out _));
    }

    [TestMethod]
    public async Task MissingImage_IsExplained_AndNothingIsSent()
    {
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);

        var error = await Assert.ThrowsExactlyAsync<ArgumentException>(() => connection.PostAsync(CreatePost("Hello", CreateImage(address: "file:///missing.png"))));

        Assert.StartsWith("Image not found", error.Message);
        Assert.IsEmpty(PostsSentTo(server));
    }

    private static (HttpStatusCode, string) TooMany(string wait) => (HttpStatusCode.TooManyRequests, $$"""{"message":"You are being rate limited.","retry_after":{{wait}},"global":false}""");

    [TestMethod]
    public async Task TooManyRequests_WaitsAsAsked_ThenPosts()
    {
        var server = CreateServerThatAnswers(TooMany("1.5"), (HttpStatusCode.OK, """{"id":"message1","channel_id":"channel"}"""));
        var time = new InstantTime();
        await using var connection = await ConnectAsync(server, time);

        var post = await connection.PostAsync(CreatePost("Hello", CreateImage()));

        Assert.AreEqual("message1", post.NetworkReferences["id"]);
        Assert.AreSequenceEqual([TimeSpan.FromSeconds(1.5)], time.Waits);
        Assert.AreEqual("Hello", ReadJson(PostsSentTo(server)[1]).GetProperty("content").GetString());
    }

    [TestMethod]
    [DataRow("1", 3)]
    [DataRow("61", 1)]
    [DataRow("null", 1)]
    public async Task TooManyRequests_GivesUp_AfterThreeTries_OrIfTheWaitIsLong(string wait, int expectedTries)
    {
        var server = CreateServerThatAnswers(TooMany(wait));
        await using var connection = await ConnectAsync(server);

        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.PostAsync(CreatePost()));

        Assert.AreEqual("Discord refused: 429 You are being rate limited.", error.Message);
        Assert.HasCount(expectedTries, PostsSentTo(server));
    }

    private const string TooBig = """{"message":"Request entity too large","code":40005}""";
    private const string Sent = """{"id":"message1","channel_id":"channel"}""";

    private static bool HasImages(SentRequest request) => request.ContentType == "multipart/form-data";

    [TestMethod]
    [DataRow(413, "<html></html>", "413 Request Entity Too Large")]
    [DataRow(413, TooBig, "413 Request entity too large")]
    [DataRow(400, """{"message":"Maximum number of attachments in a message reached (10)","code":30015}""", "400 Maximum number of attachments in a message reached (10)")]
    [DataRow(400, TooBig, "400 Request entity too large")]
    [DataRow(400, """{"message":"File uploaded exceeds the maximum size","code":50045}""", "400 File uploaded exceeds the maximum size")]
    [DataRow(400, """{"message":"Invalid file uploaded","code":50046}""", "400 Invalid file uploaded")]
    [DataRow(400, """{"message":"The provided file is invalid.","code":50110}""", "400 The provided file is invalid.")]
    [DataRow(400, """{"message":"The provided file type is invalid.","code":50123}""", "400 The provided file type is invalid.")]
    [DataRow(403, """{"message":"Access to file uploads has been limited for this guild","code":400001}""", "403 Access to file uploads has been limited for this guild")]
    [DataRow(400, """{"message":"Invalid Form Body","code":50035,"errors":{"attachments":{"0":"Too long"}}}""", """400 Invalid Form Body {"attachments":{"0":"Too long"}}""")]
    public async Task RefusedImages_AreAllLeftOut_WithAWarningForEach(int status, string body, string reason)
    {
        var server = CreateServerThatAnswers(((HttpStatusCode)status, body), (HttpStatusCode.OK, Sent));
        await using var connection = await ConnectAsync(server, ifImageRefused: "skip");
        CommonPostImage[] images = [CreateImage(), CreateImage()];

        var posted = await connection.PostAsync(CreatePost("Hello", images));

        var sent = PostsSentTo(server);
        Assert.AreSequenceEqual([true, false], sent.Select(HasImages));
        Assert.AreEqual("""{"content":"Hello","allowed_mentions":{"parse":[]}}""", Encoding.UTF8.GetString(sent[1].Body));
        Assert.AreEqual("message1", posted.NetworkReferences["id"]);
        var expected = $"Image not posted: {Icon}. Discord didn't accept this post's images. Discord refused: {reason}";
        Assert.AreSequenceEqual([expected, expected], posted.Notifications.Select(warning => warning.Message));
        Assert.IsTrue(posted.Notifications.All(warning => warning.Severity == NetworkPostNotificationSeverity.Warning));
        Assert.IsFalse(images.Any(image => image.Uploaded));
    }

    /// <summary>Discord posts nothing when there are too many requests, so a refusal after that is still a clear one.</summary>
    [TestMethod]
    public async Task ImagesRefusedAfterTooManyRequests_AreLeftOut()
    {
        var server = CreateServerThatAnswers(TooMany("1"), (HttpStatusCode.RequestEntityTooLarge, TooBig), (HttpStatusCode.OK, Sent));
        await using var connection = await ConnectAsync(server, ifImageRefused: "skip");

        var posted = await connection.PostAsync(CreatePost("Hello", CreateImage()));

        Assert.AreSequenceEqual([true, true, false], PostsSentTo(server).Select(HasImages));
        Assert.HasCount(1, posted.Notifications);
    }

    [TestMethod]
    [DataRow(null, "Hello", 413, TooBig)]
    [DataRow("stop", "Hello", 413, TooBig)]
    [DataRow("skip", "", 413, TooBig)]
    [DataRow("skip", " ", 413, TooBig)]
    [DataRow("skip", "Hello", 400, """{"message":"Invalid Form Body","code":50035,"errors":{"content":"Too long"}}""")]
    [DataRow("skip", "Hello", 400, """{"message":"Invalid Form Body","code":50035}""")]
    [DataRow("skip", "Hello", 400, """{"message":"A tag is required to create a forum post in this channel","code":40067}""")]
    [DataRow("skip", "Hello", 404, """{"message":"Unknown Webhook","code":10015}""")]
    [DataRow("skip", "Hello", 500, TooBig)]
    [DataRow("skip", "Hello", 502, "<html></html>")]
    public async Task OtherRefusals_StopThePost(string? setting, string text, int status, string body)
    {
        var server = CreateServerThatAnswers(((HttpStatusCode)status, body), (HttpStatusCode.OK, Sent));
        await using var connection = await ConnectAsync(server, ifImageRefused: setting);

        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.PostAsync(CreatePost(text, CreateImage())));

        Assert.AreEqual(status, (int?)error.StatusCode);
        Assert.HasCount(1, PostsSentTo(server));
    }

    /// <summary>It may have been posted, so sending it again could post it twice.</summary>
    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public async Task LostConnectionOrTimeout_IsNotTriedAgain(bool timeout)
    {
        Exception failure = timeout ? new TaskCanceledException("Too slow") : new HttpRequestException("Connection lost");
        var server = new FakeServer(request => request.Method == "GET" ? (HttpStatusCode.OK, """{"guild_id":"server"}""") : throw failure);
        await using var connection = await ConnectAsync(server, ifImageRefused: "skip");

        var error = await Assert.ThrowsAsync<Exception>(() => connection.PostAsync(CreatePost("Hello", CreateImage())));

        Assert.AreEqual(failure.GetType(), error.GetType());
        Assert.HasCount(1, PostsSentTo(server));
    }

    [TestMethod]
    public async Task PostRefusedWithoutItsImagesToo_IsAnError()
    {
        var server = CreateServerThatAnswers((HttpStatusCode.RequestEntityTooLarge, TooBig));
        await using var connection = await ConnectAsync(server, ifImageRefused: "skip");

        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.PostAsync(CreatePost("Hello", CreateImage())));

        Assert.AreSequenceEqual([true, false], PostsSentTo(server).Select(HasImages));
    }

    [TestMethod]
    public async Task RefusedPostWithNoImages_IsNotTriedAgain()
    {
        var server = CreateServerThatAnswers((HttpStatusCode.RequestEntityTooLarge, TooBig));
        await using var connection = await ConnectAsync(server, ifImageRefused: "skip");

        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.PostAsync(CreatePost()));

        Assert.HasCount(1, PostsSentTo(server));
    }

    /// <summary>A post that was only added to hold extra images makes no sense without any.</summary>
    [TestMethod]
    public async Task ExtraImagesThatAreRefused_StopTheThread()
    {
        var server = CreateServerThatAnswers((HttpStatusCode.OK, Sent), (HttpStatusCode.RequestEntityTooLarge, TooBig));
        await using var connection = await ConnectAsync(server, ifImageRefused: "skip");

        var error = await Assert.ThrowsExactlyAsync<ThreadPostingException>(
            () => connection.PostAsync([CreatePost("Hello"), CreatePost("(continued...)", CreateImage(), CreateImage())]));

        Assert.StartsWith("Posting stopped after 1 of 2 posts: This post was only for extra images, and none of them could be posted.", error.Message);
        Assert.HasCount(2, PostsSentTo(server));
    }

    /// <summary>The first image can be read, but the second one's own website fails.</summary>
    [TestMethod]
    public async Task ImageThatCannotBeRead_IsAnError_EvenIfImagesMayBeSkipped()
    {
        using var site = new LocalServer();
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server, ifImageRefused: "skip");

        await Assert.ThrowsExactlyAsync<HttpRequestException>(
            () => connection.PostAsync(CreatePost("Hello", CreateImage(), CreateImage(address: $"{site.Url}/picture-that-breaks"))));

        Assert.IsEmpty(PostsSentTo(server));
    }
}
