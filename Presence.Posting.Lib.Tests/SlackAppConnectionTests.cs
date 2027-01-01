using System.Net;
using System.Security.Authentication;
using System.Text;
using System.Text.Json;
using Presence.Posting.Lib.Connections;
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
    private const string Permalink = "https://example.slack.com/archives/C123/p10";
    private const string Icon = "file:///SampleData/icon.png";

    internal static SlackAccount CreateFakeAccount(string token = Token, string? ifImageRefused = null) => new("TEST2", new Dictionary<NetworkCredentialType, string?>
    {
        [NetworkCredentialType.IfImageRefused] = ifImageRefused,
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
            "chat.getPermalink" => $$"""{"ok":true,"channel":"C123","permalink":"{{Permalink}}"}""",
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

    private static async Task<SlackConnection> ConnectAsync(FakeServer server, string? ifImageRefused = null)
    {
        var connection = new SlackConnection(CreateFakeAccount(ifImageRefused: ifImageRefused), server) { Time = new InstantTime() };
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
    public async Task Post_GivesItsLink()
    {
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);

        var post = await connection.PostAsync(CreatePost());

        Assert.AreEqual("channel=C123&message_ts=1.0", BodyOf(CallsTo(server, "chat.getPermalink").Single()));
        Assert.AreEqual(Permalink, post.Link);
        Assert.AreEqual(post.Link, post.NetworkReferences["link"]);
    }

    [TestMethod]
    [DataRow(200, """{"ok":false,"error":"message_not_found"}""")]
    [DataRow(200, """{"ok":true}""")]
    [DataRow(200, "<html>")]
    [DataRow(429, "")]
    public async Task PostWithoutALink_IsStillSent_AndTheThreadCarriesOn(int status, string body)
    {
        await using var connection = await ConnectAsync(CreateServerThatAnswers("chat.getPermalink", (HttpStatusCode)status, body));

        var posted = (await connection.PostAsync([CreatePost("one"), CreatePost("two")])).ToList();

        Assert.AreSequenceEqual(["1.0", "2.0"], posted.Select(post => post.NetworkReferences["ts"]).ToList());
        Assert.IsTrue(posted.All(post => post.Link == null));
    }

    [TestMethod]
    public async Task CancellingWhileFindingALink_StillListsThePost()
    {
        using var cancellation = new CancellationTokenSource();
        var server = CreateFakeServer(request =>
        {
            if (MethodOf(request) == "chat.getPermalink") { cancellation.Cancel(); }
            cancellation.Token.ThrowIfCancellationRequested();
            return null;
        });
        await using var connection = await ConnectAsync(server);

        var error = await Assert.ThrowsExactlyAsync<ThreadPostingException>(() => connection.PostAsync([CreatePost("one"), CreatePost("two")], cancellation.Token));

        Assert.IsInstanceOfType<OperationCanceledException>(error.InnerException);
        Assert.AreEqual("1.0", error.Posted.Single().NetworkReferences["ts"]);
        Assert.IsNull(error.Posted.Single().Link);
    }

    /// <summary>Deletes with a reference made from the values that were kept, as a caller would later.</summary>
    [TestMethod]
    public async Task Delete_AlsoDeletesThePostsImages()
    {
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);
        var kept = (await connection.PostAsync(CreatePost("Hello", CreateImage(), CreateImage()))).NetworkReferences;

        Assert.IsTrue(await connection.DeletePostAsync(new SlackPostReference(kept["channel"]!, kept["ts"]!, files: kept["files"])));

        Assert.AreEqual("F1,F2", kept["files"]);
        Assert.AreSequenceEqual(["chat.delete: channel=C123&ts=1.0", "files.delete: file=F1", "files.delete: file=F2"],
            server.Requests.TakeLast(3).Select(r => $"{MethodOf(r)}: {BodyOf(r)}").ToList());
    }

    [TestMethod]
    public async Task Delete_WithoutImages_DeletesNoFiles()
    {
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);
        var post = await connection.PostAsync(CreatePost());

        await connection.DeletePostAsync(post);

        Assert.IsNull(post.NetworkReferences["files"]);
        Assert.IsEmpty(CallsTo(server, "files.delete"));
    }

    [TestMethod]
    public async Task Delete_WhenTheMessageIsRefused_KeepsItsImages()
    {
        var server = CreateServerThatAnswers("chat.delete", HttpStatusCode.OK, Refusal("cant_delete_message"));
        await using var connection = await ConnectAsync(server);

        await Assert.ThrowsExactlyAsync<SlackException>(() => connection.DeletePostAsync(new SlackPostReference("C123", "1.0", files: "F1")));

        Assert.IsEmpty(CallsTo(server, "files.delete"));
    }

    [TestMethod]
    [DataRow(200, """{"ok":false,"error":"cant_delete_file"}""", "Slack refused: cant_delete_file")]
    [DataRow(429, "", "Slack refused files.delete: 429 Too Many Requests")]
    public async Task Delete_WhenAnImageIsLeft_SaysSo_AndStillTriesTheRest(int status, string body, string reason)
    {
        var server = CreateFakeServer(request => MethodOf(request) == "files.delete" && BodyOf(request) == "file=F1" ? ((HttpStatusCode)status, body) : null);
        await using var connection = await ConnectAsync(server);

        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.DeletePostAsync(new SlackPostReference("C123", "1.0", files: "F1,F2")));

        Assert.AreEqual($"The message was deleted, but some of its images may still be in Slack's storage. Delete the post again to try them again. {reason}", error.Message);
        Assert.HasCount(2, CallsTo(server, "files.delete"));
    }

    /// <summary>As when an earlier try deleted the message, and one of its images.</summary>
    [TestMethod]
    [DataRow("file_deleted")]
    [DataRow("file_not_found")]
    public async Task DeleteAgain_DeletesWhatIsLeft(string code)
    {
        var server = CreateFakeServer(request => MethodOf(request) switch
        {
            "chat.delete" => (HttpStatusCode.OK, Refusal("message_not_found")),
            "files.delete" when BodyOf(request) == "file=F1" => (HttpStatusCode.OK, Refusal(code)),
            _ => null
        });
        await using var connection = await ConnectAsync(server);

        Assert.IsTrue(await connection.DeletePostAsync(new SlackPostReference("C123", "1.0", files: "F1,F2")));

        Assert.HasCount(2, CallsTo(server, "files.delete"));
    }

    [TestMethod]
    public async Task Delete_OfAnUnknownMessageWithoutImages_IsRefused()
    {
        await using var connection = await ConnectAsync(CreateServerThatAnswers("chat.delete", HttpStatusCode.OK, Refusal("message_not_found")));

        await Assert.ThrowsExactlyAsync<SlackException>(() => connection.DeletePostAsync(new SlackPostReference("C123", "1.0")));
    }

    /// <summary>Cancels while Slack is deleting the message, and while it's deleting an image.</summary>
    [TestMethod]
    [DataRow("chat.delete")]
    [DataRow("files.delete")]
    public async Task CancellingADeletion_DoesNotLeaveImagesBehind(string during)
    {
        using var cancellation = new CancellationTokenSource();
        var server = CreateFakeServer(request =>
        {
            if (MethodOf(request) == during) { cancellation.Cancel(); }
            return null;
        });
        await using var connection = await ConnectAsync(server);

        Assert.IsTrue(await connection.DeletePostAsync(new SlackPostReference("C123", "1.0", files: "F1,F2"), cancellation.Token));

        Assert.HasCount(2, CallsTo(server, "files.delete"));
    }

    /// <summary>If the post may have been sent after all, deleting its images would spoil it.</summary>
    [TestMethod]
    [DataRow(200, """{"ok":false,"error":"not_in_channel"}""", true)]
    [DataRow(200, """{"ok":false,"error":"internal_error"}""", false)]
    [DataRow(200, """{"ok":false,"error":"fatal_error"}""", false)]
    [DataRow(200, "{}", false)]
    [DataRow(429, "", true)]
    [DataRow(502, "", false)]
    public async Task FailedPost_DeletesItsImages_OnlyIfItWasCertainlyNotSent(int status, string body, bool deleted)
    {
        var server = CreateServerThatAnswers("chat.postMessage", (HttpStatusCode)status, body);
        await using var connection = await ConnectAsync(server);

        await Assert.ThrowsAsync<HttpRequestException>(() => connection.PostAsync(CreatePost("Hello", CreateImage())));

        Assert.HasCount(deleted ? 1 : 0, CallsTo(server, "files.delete"));
    }

    [TestMethod]
    public async Task FailedPost_IsExplained_EvenIfItsImagesCannotBeDeleted()
    {
        await using var connection = await ConnectAsync(CreateFakeServer(request => MethodOf(request) switch
        {
            "chat.postMessage" => (HttpStatusCode.OK, Refusal("not_in_channel")),
            "files.delete" => (HttpStatusCode.OK, Refusal("cant_delete_file")),
            _ => null
        }));

        var error = await Assert.ThrowsExactlyAsync<SlackException>(() => connection.PostAsync(CreatePost("Hello", CreateImage())));

        Assert.AreEqual("not_in_channel", error.Code);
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
            ["auth.test", "files.getUploadURLExternal", $"{UploadAddress}/1", "files.getUploadURLExternal", $"{UploadAddress}/2", "files.completeUploadExternal", "chat.postMessage", "chat.getPermalink"],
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

        Assert.AreSequenceEqual(["auth.test", "chat.postMessage", "chat.getPermalink"], server.Requests.Select(MethodOf).ToList());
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
        Assert.HasCount(images.Length, CallsTo(server, "files.delete"));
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

    private static FakeServer CreateServerThatRefusesImages(string code) => CreateFakeServer(request
        => MethodOf(request) == "chat.postMessage" && request.Json.TryGetProperty("blocks", out _) ? (HttpStatusCode.OK, Refusal(code)) : null);

    /// <summary>The first image is refused, at each step of uploading it, or for what it is.</summary>
    [TestMethod]
    [DataRow("files.getUploadURLExternal", 200, "file_upload_size_restricted", "Slack refused: file_upload_size_restricted")]
    [DataRow(UploadAddress + "/1", 413, "", "Slack refused an image: 413 Request Entity Too Large")]
    [DataRow("files.completeUploadExternal", 200, "file_type_not_allowed", "Slack refused: file_type_not_allowed")]
    public async Task ImageRefusedAsItIsUploaded_IsLeftOutByItself_WithAWarning(string method, int status, string code, string reason)
    {
        var refused = false;
        var server = CreateFakeServer(request =>
        {
            if (MethodOf(request) != method || refused) { return null; }
            refused = true;
            return ((HttpStatusCode)status, Refusal(code));
        });
        await using var connection = await ConnectAsync(server, "skip");
        CommonPostImage[] images = [CreateImage("first"), CreateImage("second")];

        var posted = await connection.PostAsync(CreatePost("Hello", images));

        var blocks = CallsTo(server, "chat.postMessage").Single().Json.GetProperty("blocks");
        Assert.AreEqual("second", blocks[1].GetProperty("alt_text").GetString());
        Assert.AreEqual(2, blocks.GetArrayLength());
        Assert.AreEqual($"Image not posted: {Icon}. {reason}", posted.Notifications.Single().Message);
        Assert.AreEqual(NetworkPostNotificationSeverity.Warning, posted.Notifications.Single().Severity);
        Assert.AreSequenceEqual([false, true], images.Select(image => image.Uploaded));
    }

    [TestMethod]
    public async Task ImageThatSlackCannotShow_IsLeftOut_WithAWarning()
    {
        using var site = new LocalServer();
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server, "skip");

        var posted = await connection.PostAsync(CreatePost("Hello", CreateImage(address: $"{site.Url}/drawing"), CreateImage(new string('a', 2001))));

        Assert.IsFalse(CallsTo(server, "chat.postMessage").Single().Json.TryGetProperty("blocks", out _));
        Assert.AreSequenceEqual(
            [$"Image not posted: {site.Url}/drawing. Slack can only show PNG, JPEG and GIF images.", $"Image not posted: {Icon}. Slack accepts up to 2000 characters of alt text for an image, and this has 2001."],
            posted.Notifications.Select(warning => warning.Message));
    }

    /// <summary>Slack may still be processing an invalid image, so that's tried 10 times first. The other is an administrator's choice.</summary>
    [TestMethod]
    [DataRow("invalid_blocks", 11)]
    [DataRow("slack_connect_file_link_sharing_blocked", 2)]
    public async Task PostRefusedForItsImages_IsSentWithoutThem_WithAWarningForEach(string code, int attempts)
    {
        var server = CreateServerThatRefusesImages(code);
        await using var connection = await ConnectAsync(server, "skip");

        var posted = await connection.PostAsync(CreatePost("Hello", CreateImage(), CreateImage()));

        Assert.AreEqual("Hello", CallsTo(server, "chat.postMessage")[^1].Json.GetProperty("text").GetString());
        Assert.HasCount(attempts, CallsTo(server, "chat.postMessage"));
        Assert.HasCount(2, CallsTo(server, "files.delete"));
        Assert.HasCount(2, posted.Notifications);
        Assert.IsNull(posted.NetworkReferences["files"]);
    }

    /// <summary>A post that was only added to hold extra images makes no sense without any. They're refused one by one, or with the post.</summary>
    [TestMethod]
    [DataRow("files.completeUploadExternal", "file_type_not_allowed", 0)]
    [DataRow("chat.postMessage", "slack_connect_file_link_sharing_blocked", 2)]
    public async Task ExtraImagesThatAreAllRefused_StopTheThread(string method, string code, int deleted)
    {
        var server = CreateFakeServer(request => MethodOf(request) == method
            && (method != "chat.postMessage" || request.Json.TryGetProperty("blocks", out _)) ? (HttpStatusCode.OK, Refusal(code)) : null);
        await using var connection = await ConnectAsync(server, "skip");

        var error = await Assert.ThrowsExactlyAsync<ThreadPostingException>(
            () => connection.PostAsync([CreatePost("Hello"), CreatePost("(continued...)", CreateImage(), CreateImage())]));

        Assert.StartsWith($"Posting stopped after 1 of 2 posts: This post was only for extra images, and none of them could be posted. Image not posted: {Icon}. ", error.Message);
        Assert.HasCount(1, CallsTo(server, "chat.postMessage").Where(request => !request.Json.TryGetProperty("blocks", out _)));
        Assert.HasCount(deleted, CallsTo(server, "files.delete"));
    }

    [TestMethod]
    public async Task ExtraImages_ArePosted_IfOneIsAccepted()
    {
        var uploads = 0;
        var server = CreateFakeServer(request
            => MethodOf(request) == "files.completeUploadExternal" && ++uploads != 2 ? (HttpStatusCode.OK, Refusal("file_type_not_allowed")) : null);
        await using var connection = await ConnectAsync(server, "skip");

        var posted = await connection.PostAsync(CreatePost("(continued...)", CreateImage(), CreateImage(), CreateImage()));

        Assert.AreEqual(2, CallsTo(server, "chat.postMessage").Single().Json.GetProperty("blocks").GetArrayLength());
        Assert.HasCount(2, posted.Notifications);
    }

    /// <summary>Each of these is an error, even if images may be skipped.</summary>
    [TestMethod]
    [DataRow("stop", "Hello", "chat.postMessage", "invalid_blocks")]
    [DataRow("skip", "", "chat.postMessage", "invalid_blocks")]
    [DataRow("skip", " ", "files.completeUploadExternal", "file_type_not_allowed")]
    [DataRow("skip", "Hello", "files.getUploadURLExternal", "missing_scope")]
    [DataRow("skip", "Hello", "chat.postMessage", "not_in_channel")]
    public async Task OtherRefusals_StopThePost(string setting, string text, string method, string code)
    {
        var server = CreateServerThatAnswers(method, HttpStatusCode.OK, Refusal(code));
        await using var connection = await ConnectAsync(server, setting);

        var error = await Assert.ThrowsExactlyAsync<SlackException>(() => connection.PostAsync(CreatePost(text, CreateImage())));

        Assert.AreEqual(code, error.Code);
        Assert.IsTrue(CallsTo(server, "chat.postMessage").All(request => request.Json.TryGetProperty("blocks", out _)));
    }

    /// <summary>The post may have been sent, so sending it again could post it twice.</summary>
    [TestMethod]
    [DataRow(502)]
    [DataRow(null)]
    public async Task LostConnection_IsNeverTriedAgain(int? status)
    {
        var server = CreateFakeServer(request => MethodOf(request) != "chat.postMessage" ? null
            : status is { } code ? ((HttpStatusCode)code, "") : throw new HttpRequestException("Connection lost"));
        await using var connection = await ConnectAsync(server, "skip");

        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.PostAsync(CreatePost("Hello", CreateImage())));

        Assert.HasCount(1, CallsTo(server, "chat.postMessage"));
    }

    [TestMethod]
    public async Task UploadThatFailsPartWay_DeletesTheImagesBeforeIt()
    {
        var server = CreateServerThatAnswers($"{UploadAddress}/2", HttpStatusCode.BadGateway, "");
        await using var connection = await ConnectAsync(server, "skip");

        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.PostAsync(CreatePost("Hello", CreateImage(), CreateImage())));

        Assert.AreEqual("file=F1", BodyOf(CallsTo(server, "files.delete").Single()));
        Assert.IsEmpty(CallsTo(server, "chat.postMessage"));
    }

    [TestMethod]
    public async Task MissingImage_IsAnError_EvenIfImagesMayBeSkipped()
    {
        using var site = new LocalServer();
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server, "skip");

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => connection.PostAsync(CreatePost("Hello", CreateImage(address: $"{site.Url}/gone.png"))));

        Assert.HasCount(1, server.Requests);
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
