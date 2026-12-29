using System.Net;
using System.Security.Authentication;
using System.Text;
using System.Text.Json;
using Presence.Posting.Lib.Connections.Mastodon;
using Presence.Posting.Lib.Connections.Slack;
using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Networks.Slack;
using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Tests;

namespace Presence.Posting.Lib.Tests;

[TestClass]
[TestCategory("Unit")]
public class SlackAppConnectionTests
{
    private const string Secret = "not-a-real-token";
    private const string Token = $"xoxb-{Secret}";
    private const string UploadAddress = "https://files.example/upload/secret-address";
    private const string Icon = "file:///SampleData/icon.png";

    internal static SlackAccount CreateFakeAccount(string token = Token) => new("TEST2", new Dictionary<NetworkCredentialType, string?>
    {
        [NetworkCredentialType.BotToken] = token,
        [NetworkCredentialType.Channel] = "announcements"
    });

    /// <summary>Accepts everything. It numbers its messages and files from 1.</summary>
    /// <param name="respond">Answers a request instead, unless it returns null.</param>
    internal static FakeServer CreateFakeServer(Func<SentRequest, (HttpStatusCode, string)?>? respond = null)
    {
        var (messages, files) = (0, 0);
        return new FakeServer(request => respond?.Invoke(request) ?? (HttpStatusCode.OK, MethodOf(request) switch
        {
            "chat.postMessage" => $$"""{"ok":true,"channel":"C123","ts":"{{++messages}}.0"}""",
            "files.getUploadURLExternal" => $$"""{"ok":true,"upload_url":"{{UploadAddress}}/{{++files}}","file_id":"F{{files}}"}""",
            _ => """{"ok":true}"""
        }));
    }

    /// <summary>Accepts everything but one method, which gives this answer.</summary>
    private static FakeServer CreateServerThatAnswers(string method, HttpStatusCode status, string body)
        => CreateFakeServer(request => MethodOf(request) == method ? (status, body) : null);

    private static string Refusal(string code) => $$"""{"ok":false,"error":"{{code}}"}""";

    /// <summary>The method of Slack's Web API that was called, eg. <c>auth.test</c>, or the whole address for anything else.</summary>
    private static string MethodOf(SentRequest request) => request.Url.Replace("https://slack.com/api/", "", StringComparison.Ordinal);

    private static List<SentRequest> CallsTo(FakeServer server, string method) => server.Requests.Where(r => MethodOf(r) == method).ToList();

    private static string BodyOf(SentRequest request) => Encoding.UTF8.GetString(request.Body);

    private static async Task<SlackConnection> ConnectAsync(FakeServer server)
    {
        var connection = new SlackConnection(CreateFakeAccount(), server) { Time = new InstantTime() };
        Assert.IsTrue(await connection.ConnectAsync());
        return connection;
    }

    private static CommonPost CreatePost(string text = "Hello", params CommonPostImage[] images)
        => new(0, SlackThreadComposer.SlackPostRenderRules) { Message = [new SocialSnippet(text)], Images = images };

    private static CommonPostImage CreateImage(string altText = "alt text", string address = Icon) => new() { SourceUrl = address, AltText = altText };

    [TestMethod]
    public async Task Connect_ChecksTheToken()
    {
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);

        Assert.AreEqual("auth.test", MethodOf(server.Requests.Single()));
        Assert.AreEqual($"Bearer {Token}", server.Requests.Single().Authorization);
        await connection.DisconnectAsync();
        Assert.IsFalse(connection.Connected);
    }

    [TestMethod]
    [DataRow("invalid_auth")]
    [DataRow("token_revoked")]
    public async Task Connect_WithARefusedToken_SaysWhatToDo(string code)
    {
        await using var connection = new SlackConnection(CreateFakeAccount(), CreateServerThatAnswers("auth.test", HttpStatusCode.OK, Refusal(code)));

        var error = await Assert.ThrowsExactlyAsync<AuthenticationException>(() => connection.ConnectAsync());

        Assert.AreEqual($"Slack refused the token ({code}). Copy the Bot User OAuth Token from your Slack app again.", error.Message);
        Assert.IsFalse(connection.Connected);
    }

    [TestMethod]
    [DataRow("https://hooks.slack.com/services/XXX/YYY/" + Secret)]
    [DataRow("xoxp-" + Secret)]
    [DataRow(Token + "\n")]
    public async Task Connect_WithSomethingElse_IsRefused(string token)
    {
        var server = CreateFakeServer();
        await using var connection = new SlackConnection(CreateFakeAccount(token), server);

        var error = await Assert.ThrowsExactlyAsync<ArgumentException>(() => connection.ConnectAsync());

        Assert.AreEqual("Invalid credential: BotToken. It should be the Bot User OAuth Token from your Slack app, which starts with xoxb-", error.Message);
        Assert.IsEmpty(server.Requests);
    }

    [TestMethod]
    public async Task Connect_WhenSlackIsDown_IsNotABadToken()
    {
        await using var connection = new SlackConnection(CreateFakeAccount(), CreateServerThatAnswers("auth.test", HttpStatusCode.ServiceUnavailable, ""));

        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.ConnectAsync());

        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, error.StatusCode);
        Assert.IsFalse(connection.Connected);
    }

    [TestMethod]
    public async Task PostBeforeConnecting_IsExplained()
    {
        await using var connection = new SlackConnection(CreateFakeAccount());

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => connection.PostAsync(CreatePost()));
    }

    [TestMethod]
    public async Task Post_SendsItsTextToTheChannel()
    {
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);

        var post = await connection.PostAsync(CreatePost("Hello & welcome"));

        var message = CallsTo(server, "chat.postMessage").Single();
        Assert.AreEqual("application/json", message.ContentType);
        Assert.AreEqual("announcements", message.Json.GetProperty("channel").GetString());
        Assert.AreEqual("Hello &amp; welcome", message.Json.GetProperty("text").GetString());
        Assert.IsFalse(message.Json.TryGetProperty("thread_ts", out _));
        Assert.AreEqual("C123", post.NetworkReferences["channel"]);
        Assert.AreEqual("1.0", post.NetworkReferences["ts"]);
    }

    [TestMethod]
    public async Task Thread_RepliesToItsFirstPost()
    {
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);

        await connection.PostAsync([CreatePost("one"), CreatePost("two"), CreatePost("three")]);

        var replies = CallsTo(server, "chat.postMessage").Skip(1).Select(r => $"{r.Json.GetProperty("text")} to {r.Json.GetProperty("thread_ts")}").ToList();
        Assert.AreSequenceEqual(["two to 1.0", "three to 1.0"], replies);
    }

    [TestMethod]
    public async Task Reply_ToAReferenceYouKept()
    {
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);

        await connection.PostAsync(CreatePost(), new SlackPostReference("C123", "42.0"));

        Assert.AreEqual("42.0", CallsTo(server, "chat.postMessage").Single().Json.GetProperty("thread_ts").GetString());
    }

    [TestMethod]
    public async Task Delete_UsesTheChannelsId()
    {
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);

        Assert.IsTrue(await connection.DeletePostAsync(await connection.PostAsync(CreatePost())));

        Assert.AreEqual("channel=C123&ts=1.0", BodyOf(CallsTo(server, "chat.delete").Single()));
    }

    [TestMethod]
    public async Task Delete_OfAnotherNetworksPost_IsRefused()
    {
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => connection.DeletePostAsync(new MastodonPostReference("456")));

        Assert.IsEmpty(CallsTo(server, "chat.delete"));
    }

    [TestMethod]
    [DataRow("not_in_channel", "The Slack app isn't in the channel (not_in_channel). Invite the app to it. To post in public channels without an invitation, the app needs chat:write.public: reinstall it after adding that.")]
    [DataRow("channel_not_found", "Slack can't post to the channel (channel_not_found). Check its name. If it's private, invite the app to it, and use its ID.")]
    [DataRow("missing_scope", "The Slack app needs another permission (missing_scope). It needs chat:write, chat:write.public and files:write. Reinstall it after adding them.")]
    [DataRow("something_else", "Slack refused: something_else")]
    public async Task FailedPost_SaysWhatToDo(string code, string expected)
    {
        await using var connection = await ConnectAsync(CreateServerThatAnswers("chat.postMessage", HttpStatusCode.OK, Refusal(code)));

        var error = await Assert.ThrowsExactlyAsync<SlackException>(() => connection.PostAsync(CreatePost()));

        Assert.AreEqual(expected, error.Message);
    }

    [TestMethod]
    [DataRow(200, """{"ok":false,"error":"invalid_auth"}""")]
    [DataRow(200, "<html>" + Token + "</html>")]
    [DataRow(429, "")]
    [DataRow(502, "<html>" + Token + "</html>")]
    public async Task Errors_NeverIncludeTheToken(int status, string body)
    {
        await using var connection = await ConnectAsync(CreateServerThatAnswers("chat.postMessage", (HttpStatusCode)status, body));

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => connection.PostAsync(CreatePost()));

        Assert.DoesNotContain(Secret, error.ToString());
    }

    [TestMethod]
    public async Task Images_AreUploaded_ThenShownInOrder_WithTheirAltText()
    {
        using var site = new LocalServer();
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);
        CommonPostImage[] images = [CreateImage("the first – 😀"), CreateImage("the second", $"{site.Url}/picture")];

        await connection.PostAsync(CreatePost("Hello", images));

        Assert.AreSequenceEqual(
            ["auth.test", "files.getUploadURLExternal", $"{UploadAddress}/1", "files.getUploadURLExternal", $"{UploadAddress}/2", "files.completeUploadExternal", "chat.postMessage"],
            server.Requests.Select(MethodOf).ToList());
        Assert.AreSequenceEqual(await File.ReadAllBytesAsync("SampleData/icon.png"), server.Requests[2].Body);
        Assert.AreEqual("""files=[{"id":"F1"},{"id":"F2"}]""", WebUtility.UrlDecode(BodyOf(server.Requests[5])));
        var blocks = server.Requests[6].Json.GetProperty("blocks").EnumerateArray().ToList();
        Assert.AreEqual("section", blocks[0].GetProperty("type").GetString());
        Assert.AreSequenceEqual(["F1: the first – 😀", "F2: the second"],
            blocks.Skip(1).Select(b => $"{b.GetProperty("slack_file").GetProperty("id")}: {b.GetProperty("alt_text")}").ToList());
        Assert.IsTrue(images.All(image => image.Uploaded));
    }

    [TestMethod]
    public async Task Upload_DoesNotSendTheToken_OrTheFilesName()
    {
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);

        await connection.PostAsync(CreatePost("Hello", CreateImage()));

        Assert.IsNull(CallsTo(server, $"{UploadAddress}/1").Single().Authorization);
        Assert.StartsWith("filename=image.png&length=", BodyOf(CallsTo(server, "files.getUploadURLExternal").Single()));
    }

    [TestMethod]
    public async Task PostWithoutImages_UploadsNothing()
    {
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);

        await connection.PostAsync(CreatePost());

        Assert.AreSequenceEqual(["auth.test", "chat.postMessage"], server.Requests.Select(MethodOf).ToList());
        Assert.IsFalse(server.Requests[1].Json.TryGetProperty("blocks", out _));
    }

    [TestMethod]
    public async Task ImagesStillBeingProcessed_AreTriedAgain()
    {
        var refusals = 2;
        var server = CreateFakeServer(request => MethodOf(request) == "chat.postMessage" && refusals-- > 0 ? (HttpStatusCode.OK, Refusal("invalid_blocks")) : null);
        await using var connection = await ConnectAsync(server);

        await connection.PostAsync(CreatePost("Hello", CreateImage()));

        Assert.HasCount(3, CallsTo(server, "chat.postMessage"));
        Assert.HasCount(1, CallsTo(server, "files.getUploadURLExternal"));
    }

    [TestMethod]
    [DataRow(true, 10)]
    [DataRow(false, 1)]
    public async Task InvalidBlocks_GivesUp_AfterTenTries_OrAtOnceWithoutImages(bool hasImage, int expectedTries)
    {
        var server = CreateServerThatAnswers("chat.postMessage", HttpStatusCode.OK, Refusal("invalid_blocks"));
        await using var connection = await ConnectAsync(server);
        CommonPostImage[] images = hasImage ? [CreateImage()] : [];

        var error = await Assert.ThrowsExactlyAsync<SlackException>(() => connection.PostAsync(CreatePost("Hello", images)));

        Assert.AreEqual("Slack couldn't show this post's images (invalid_blocks).", error.Message);
        Assert.HasCount(expectedTries, CallsTo(server, "chat.postMessage"));
        Assert.IsFalse(images.Any(image => image.Uploaded));
    }

    /// <summary>The first image is fine, but isn't uploaded either.</summary>
    [TestMethod]
    [DataRow("/drawing", "Slack can only show PNG, JPEG and GIF images: ")]
    [DataRow("/gone.png", "Image not found: ")]
    public async Task UnsuitableImage_IsExplained_AndNothingIsSent(string path, string expected)
    {
        using var site = new LocalServer();
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);

        var error = await Assert.ThrowsExactlyAsync<ArgumentException>(() => connection.PostAsync(CreatePost("Hello", CreateImage(), CreateImage(address: site.Url + path))));

        Assert.StartsWith(expected, error.Message);
        Assert.HasCount(1, server.Requests);
    }

    [TestMethod]
    public async Task AltTextTooLongForSlack_IsExplained_AndNothingIsSent()
    {
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);

        await connection.PostAsync(CreatePost("Hello", CreateImage(new string('a', 2000))));
        var sent = server.Requests.Count;
        var error = await Assert.ThrowsExactlyAsync<ArgumentException>(() => connection.PostAsync(CreatePost("Hello", CreateImage(), CreateImage(new string('a', 2001)))));

        Assert.AreEqual($"Slack accepts up to 2000 characters of alt text for an image, and this has 2001: {Icon}", error.Message);
        Assert.HasCount(sent, server.Requests);
    }

    [TestMethod]
    public async Task FailedUpload_IsExplained_WithoutItsAddress()
    {
        var server = CreateServerThatAnswers($"{UploadAddress}/1", HttpStatusCode.InternalServerError, "");
        await using var connection = await ConnectAsync(server);

        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.PostAsync(CreatePost("Hello", CreateImage())));

        Assert.AreEqual("Slack refused an image: 500 Internal Server Error", error.Message);
        Assert.DoesNotContain("secret-address", error.ToString());
        Assert.IsEmpty(CallsTo(server, "chat.postMessage"));
    }
}
