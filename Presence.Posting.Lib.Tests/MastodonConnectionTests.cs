using System.Net;
using System.Security.Authentication;
using System.Text;
using System.Text.Json;
using Presence.Posting.Lib.Connections;
using Presence.Posting.Lib.Connections.Mastodon;
using Presence.Posting.Lib.Connections.Slack;
using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Constants;
using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.IO;
using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Networks.Mastodon;
using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Tests;

namespace Presence.Posting.Lib.Tests;

[TestClass]
[TestCategory("Unit")]
public class MastodonConnectionTests
{
    private const string Token = "secret-token";
    private const string Icon = "file:///SampleData/icon.png";

    internal static MastodonAccount CreateFakeAccount(string server = "mastodon.example", string? visibility = null, string? ifImageRefused = null) => new("TEST3", new Dictionary<NetworkCredentialType, string?>
    {
        [NetworkCredentialType.Visibility] = visibility,
        [NetworkCredentialType.IfImageRefused] = ifImageRefused,
        [NetworkCredentialType.Server] = server,
        [NetworkCredentialType.AccessToken] = Token
    });

    /// <summary>A server that accepts any account, and numbers its posts and images from 1.</summary>
    /// <param name="checksUntilReady">How many times to say that an image is still being processed.</param>
    /// <param name="respond">Answers a request instead, unless it returns null.</param>
    internal static FakeServer CreateFakeServer(int checksUntilReady = 0, Func<SentRequest, (HttpStatusCode, string)?>? respond = null)
    {
        var posts = 0;
        var images = 0;
        return new FakeServer(request => respond?.Invoke(request) ?? (HttpStatusCode.OK, request switch
        {
            { Method: "POST", Url: "https://mastodon.example/api/v1/statuses" } => $$"""{"id":"post{{++posts}}","url":"https://mastodon.example/@test/post{{posts}}"}""",
            { Method: "POST", Url: "https://mastodon.example/api/v2/media" } => Media(++images),
            { Method: "GET" } when request.Url.Contains("/api/v1/media/") => Media(images, --checksUntilReady),
            _ => "{}"
        }));

        string Media(int id, int? checksLeft = null)
            => $$"""{"id":"image{{id}}","url":{{((checksLeft ?? checksUntilReady) > 0 ? "null" : "\"https://files.example/image\"")}}}""";
    }

    /// <summary>Accepts the account, then refuses everything else.</summary>
    private static FakeServer CreateServerThatRefuses(HttpStatusCode status, string body)
        => new(request => request.Method == "GET" ? (HttpStatusCode.OK, "{}") : (status, body));

    private static async Task<MastodonConnection> ConnectAsync(FakeServer server, InstantTime? time = null, string? ifImageRefused = null)
    {
        var connection = new MastodonConnection(CreateFakeAccount(ifImageRefused: ifImageRefused), server) { Time = time ?? new InstantTime() };
        Assert.IsTrue(await connection.ConnectAsync());
        return connection;
    }

    private static CommonPost CreatePost(string text = "Hello", params CommonPostImage[] images)
        => new(0, MastodonThreadComposer.MastodonPostRenderRules) { Message = [new SocialSnippet(text)], Images = images };

    private static CommonPostImage CreateImage(string altText = "alt text", string address = Icon) => new() { SourceUrl = address, AltText = altText };

    private static List<JsonElement> PostsSentTo(FakeServer server)
        => server.Requests.Where(r => r.Method == "POST" && r.Url.EndsWith("/statuses", StringComparison.Ordinal)).Select(r => r.Json).ToList();

    [TestMethod]
    public async Task Connect_ChecksTheAccount_WithTheToken()
    {
        var server = CreateFakeServer();

        await using var connection = await ConnectAsync(server);

        var request = server.Requests.Single();
        Assert.AreEqual("GET https://mastodon.example/api/v1/accounts/verify_credentials", $"{request.Method} {request.Url}");
        Assert.AreEqual($"Bearer {Token}", request.Authorization);
        Assert.IsTrue(connection.Connected);
        await connection.DisconnectAsync();
        Assert.IsFalse(connection.Connected);
    }

    [TestMethod]
    [DataRow(401, """{"error":"The access token is invalid"}""", typeof(AuthenticationException),
        "mastodon.example refused the access token: The access token is invalid. Copy it again from Preferences > Development on your server.")]
    [DataRow(403, """{"error":"This action is outside the authorized scopes"}""", typeof(AuthenticationException),
        "Mastodon refused: 403 This action is outside the authorized scopes. The application needs these permissions: profile, write:media, write:statuses. After changing them, copy the new access token.")]
    [DataRow(503, "<html></html>", typeof(HttpRequestException), "Mastodon refused: 503 Service Unavailable")]
    [DataRow(404, "<html></html>", typeof(HttpRequestException), NotMastodon)]
    [DataRow(301, "", typeof(HttpRequestException), NotMastodon)]
    [DataRow(200, "<html></html>", typeof(HttpRequestException), NotMastodon)]
    public async Task Connect_ThatFails_SaysWhatToDo(int status, string body, Type expectedType, string expected)
    {
        await using var connection = new MastodonConnection(CreateFakeAccount(), new FakeServer(_ => ((HttpStatusCode)status, body)));

        var error = await Assert.ThrowsAsync<Exception>(() => connection.ConnectAsync());

        Assert.IsInstanceOfType(error, expectedType);
        Assert.AreEqual(expected, error.Message);
        Assert.DoesNotContain(Token, error.ToString());
        Assert.IsFalse(connection.Connected);
    }

    private const string NotMastodon = "mastodon.example didn't answer as a Mastodon server does. Check the Server setting: it should be the address where you sign in.";

    [TestMethod]
    public async Task Connect_ToSomethingThatIsNotAnAddress_IsExplained()
    {
        await using var connection = new MastodonConnection(CreateFakeAccount("my server"), CreateFakeServer());

        var error = await Assert.ThrowsExactlyAsync<ArgumentException>(() => connection.ConnectAsync());

        Assert.AreEqual("Invalid credential: Server. It should be the name of a server, eg. mastodon.social", error.Message);
    }

    [TestMethod]
    public async Task Thread_IsPostedAsReplies()
    {
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);

        await connection.PostAsync([CreatePost("one"), CreatePost("two"), CreatePost("three")]);

        var posts = PostsSentTo(server);
        Assert.AreSequenceEqual(["one", "two", "three"], posts.Select(post => post.GetProperty("status").GetString()).ToList());
        Assert.IsFalse(posts[0].TryGetProperty("in_reply_to_id", out _));
        Assert.AreSequenceEqual(["post1", "post2"], posts.Skip(1).Select(post => post.GetProperty("in_reply_to_id").GetString()).ToList());
    }

    [TestMethod]
    [DataRow("public", "public")]
    [DataRow("quiet-public", "unlisted")]
    [DataRow("Followers", "private")]
    public async Task Visibility_IsSentWithEveryPost(string setting, string expected)
    {
        var server = CreateFakeServer();
        await using var connection = new MastodonConnection(CreateFakeAccount(visibility: setting), server) { Time = new InstantTime() };
        await connection.ConnectAsync();

        await connection.PostAsync([CreatePost("one"), CreatePost("two")]);

        Assert.AreSequenceEqual([expected, expected], PostsSentTo(server).Select(post => post.GetProperty("visibility").GetString()));
    }

    /// <summary>So that Mastodon uses the account's own default for who sees the post.</summary>
    [TestMethod]
    [DataRow(null)]
    [DataRow("")]
    public async Task PlainPost_SendsOnlyItsText(string? visibility)
    {
        var server = CreateFakeServer();
        await using var connection = new MastodonConnection(CreateFakeAccount(visibility: visibility), server) { Time = new InstantTime() };
        await connection.ConnectAsync();

        await connection.PostAsync(CreatePost());

        Assert.AreEqual("status", PostsSentTo(server).Single().EnumerateObject().Single().Name);
    }

    [TestMethod]
    public async Task Post_ReturnsItsIdAndLink()
    {
        await using var connection = await ConnectAsync(CreateFakeServer());

        var post = await connection.PostAsync(CreatePost());

        Assert.AreEqual("https://mastodon.example/@test/post1", post.Link);
        Assert.AreEqual("post1", post.NetworkReferences["id"]);
        Assert.AreEqual(post.Link, post.NetworkReferences["link"]);
    }

    [TestMethod]
    [DataRow(422, """{"error":"Validation failed: Text character limit of 500 exceeded"}""", "Mastodon refused: 422 Validation failed: Text character limit of 500 exceeded")]
    [DataRow(429, """{"error":"Too many requests"}""", "Mastodon refused: 429 Too many requests")]
    [DataRow(403, """{"error":"This action is outside the authorized scopes"}""",
        "Mastodon refused: 403 This action is outside the authorized scopes. The application needs these permissions: profile, write:media, write:statuses. After changing them, copy the new access token.")]
    public async Task RefusedPost_SaysWhy_AndIsNotSentAgain(int status, string body, string expected)
    {
        var server = CreateServerThatRefuses((HttpStatusCode)status, body);
        await using var connection = await ConnectAsync(server);

        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.PostAsync(CreatePost()));

        Assert.AreEqual(expected, error.Message);
        Assert.AreEqual((HttpStatusCode)status, error.StatusCode);
        Assert.HasCount(1, PostsSentTo(server));
    }

    private static (HttpStatusCode, string) LoseConnection() => throw new HttpRequestException("The connection was lost");

    private static (HttpStatusCode, string) TimeOut() => throw new TaskCanceledException("It took too long", new TimeoutException());

    private static (HttpStatusCode, string) Unavailable() => (HttpStatusCode.ServiceUnavailable, "<html></html>");

    private static (HttpStatusCode, string) AnswerOddly() => (HttpStatusCode.OK, "<html></html>");

    private static IEnumerable<Func<(HttpStatusCode, string)>> BriefFailures => [LoseConnection, TimeOut, Unavailable, AnswerOddly];

    /// <summary>A server that keeps posts by their key, as Mastodon does, but fails instead of saying so for the first few requests.</summary>
    private static FakeServer CreateServerThatLosesReplies(Dictionary<string, string> kept, params Func<(HttpStatusCode, string)>[] failures)
    {
        var remaining = new Queue<Func<(HttpStatusCode, string)>>(failures);
        return new FakeServer(request =>
        {
            if (request.Method != "POST") { return (HttpStatusCode.OK, "{}"); }
            Assert.IsNotNull(request.IdempotencyKey);
            kept.TryAdd(request.IdempotencyKey, $$"""{"id":"post{{kept.Count + 1}}"}""");
            return remaining.TryDequeue(out var fail) ? fail() : (HttpStatusCode.OK, kept[request.IdempotencyKey]);
        });
    }

    [TestMethod]
    [DynamicData(nameof(BriefFailures))]
    public async Task PostWhoseReplyIsLost_IsSentAgain_ButNotRepeated(Func<(HttpStatusCode, string)> fail)
    {
        var kept = new Dictionary<string, string>();
        var server = CreateServerThatLosesReplies(kept, fail);
        await using var connection = await ConnectAsync(server);

        var post = await connection.PostAsync(CreatePost());

        Assert.HasCount(2, PostsSentTo(server));
        Assert.AreEqual("post1", post.NetworkReferences["id"]);
        Assert.HasCount(1, kept);
    }

    [TestMethod]
    public async Task PostsWithTheSameText_AreBothPosted()
    {
        var kept = new Dictionary<string, string>();
        await using var connection = await ConnectAsync(CreateServerThatLosesReplies(kept));

        await connection.PostAsync([CreatePost(), CreatePost()]);

        Assert.HasCount(2, kept);
    }

    [TestMethod]
    [DynamicData(nameof(BriefFailures))]
    public async Task PostThatKeepsFailing_IsTried3Times_ThenSaysToCheck(Func<(HttpStatusCode, string)> fail)
    {
        var server = CreateServerThatLosesReplies([], fail, fail, fail);
        var time = new InstantTime();
        await using var connection = await ConnectAsync(server, time);

        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.PostAsync(CreatePost()));

        Assert.StartsWith(Unclear, error.Message);
        Assert.DoesNotContain(Token, error.ToString());
        Assert.HasCount(3, PostsSentTo(server));
        Assert.AreSequenceEqual([TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(5)], time.Waits);
    }

    private const string Unclear = "It's unclear whether this post was sent. Check your account on mastodon.example before you send it again. The problem was: ";

    /// <summary>Mastodon limits requests before it looks at the key, so this doesn't mean that the first try failed.</summary>
    [TestMethod]
    public async Task PostRefusedAfterALostReply_SaysToCheck()
    {
        var server = CreateServerThatLosesReplies([], LoseConnection, () => (HttpStatusCode.TooManyRequests, """{"error":"Too many requests"}"""));
        await using var connection = await ConnectAsync(server);

        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.PostAsync(CreatePost()));

        Assert.AreEqual($"{Unclear}Mastodon refused: 429 Too many requests", error.Message);
        Assert.AreEqual(HttpStatusCode.TooManyRequests, error.StatusCode);
        Assert.HasCount(2, PostsSentTo(server));
    }

    [TestMethod]
    public async Task CancellingTheWaitToTryAgain_StopsIt_AndSaysToCheck()
    {
        using var cancellation = new CancellationTokenSource();
        var server = CreateServerThatLosesReplies([], () => { cancellation.Cancel(); return LoseConnection(); });
        await using var connection = await ConnectAsync(server);

        var error = await Assert.ThrowsExactlyAsync<ThreadPostingException>(() => connection.PostAsync([CreatePost()], cancellation.Token));

        Assert.IsInstanceOfType<OperationCanceledException>(error.InnerException);
        Assert.AreEqual($"Posting stopped after 0 of 1 posts: {Unclear}The connection was lost", error.Message);
        Assert.HasCount(1, PostsSentTo(server));
    }

    [TestMethod]
    [DataRow("my-tag", "Mastodon cuts the hashtag #my-tag short: it links #my, and shows the rest as text. To keep it whole, use only letters, numbers and _.")]
    [DataRow("#open source", "Mastodon cuts the hashtag #open source short: it links #open, and shows the rest as text. To keep it whole, use only letters, numbers and _.")]
    [DataRow("2024", "Mastodon shows #2024 as text, not as a hashtag. To make it one, start with a letter, and use only letters, numbers and _.")]
    [DataRow("2024-review", "Mastodon shows #2024-review as text, not as a hashtag. To make it one, start with a letter, and use only letters, numbers and _.")]
    public async Task HashtagThatMastodonChanges_IsPosted_WithAWarning(string tag, string expected)
    {
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);

        var posted = await connection.PostAsync(CreatePostWithTag(tag));

        Assert.AreEqual($"Hello\n\n#{tag.TrimStart('#')}", PostsSentTo(server).Single().GetProperty("status").GetString());
        var warning = posted.Notifications.Single();
        Assert.AreEqual(expected, warning.Message);
        Assert.AreEqual(NetworkPostNotificationType.Hashtag, warning.NotificationType);
        Assert.AreEqual(NetworkPostNotificationSeverity.Warning, warning.Severity);
    }

    [TestMethod]
    [DataRow("Presence")]
    [DataRow("#my_tag")]
    [DataRow("a")]
    [DataRow("100DaysOfCode")]
    [DataRow("2024_25")]
    [DataRow("café")]
    [DataRow("cafe\u0301")]
    [DataRow("日本語")]
    [DataRow("हिन्दी")]
    [DataRow("col·lecció")]
    [DataRow("tag ")]
    [DataRow("tag\n")]
    [DataRow(" ")]
    public async Task HashtagThatMastodonKeeps_HasNoWarning(string tag)
    {
        await using var connection = await ConnectAsync(CreateFakeServer());

        var posted = await connection.PostAsync(CreatePostWithTag(tag));

        Assert.IsEmpty(posted.Notifications);
    }

    /// <summary>Only a tag is meant to be a hashtag.</summary>
    [TestMethod]
    public async Task HyphensInText_HaveNoWarning()
    {
        await using var connection = await ConnectAsync(CreateFakeServer());

        Assert.IsEmpty((await connection.PostAsync(CreatePost("A well-known #1-rated thing"))).Notifications);
    }

    private static CommonPost CreatePostWithTag(string tag, params CommonPostImage[] images)
        => new(0, MastodonThreadComposer.MastodonPostRenderRules) { Message = [new SocialSnippet("Hello")], Suffix = [new SocialSnippet(tag, SnippetType.Tag)], Images = images };

    [TestMethod]
    public async Task Delete_AsksForThatPost()
    {
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);

        Assert.IsTrue(await connection.DeletePostAsync(new MastodonPostReference("123")));

        var request = server.Requests.Last();
        Assert.AreEqual("DELETE https://mastodon.example/api/v1/statuses/123", $"{request.Method} {request.Url}");
    }

    [TestMethod]
    public async Task Delete_OfAnotherNetworksPost_IsRefused()
    {
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => connection.DeletePostAsync(new SlackWebhookPostReference(null, CreatePost())));

        Assert.HasCount(1, server.Requests);
    }

    [TestMethod]
    public async Task PostBeforeConnecting_IsExplained()
    {
        await using var connection = new MastodonConnection(CreateFakeAccount());

        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => connection.PostAsync(CreatePost()));
    }

    /// <summary>The tools pass threads as JSON, which can't hold the rule that counts addresses.</summary>
    [TestMethod]
    public async Task Text_SurvivesTheTrip_BetweenTheTools()
    {
        var composed = new MastodonThreadComposer().Compose(new ThreadCompositionRequest
        {
            Message = [new("Read the"), new("guide", SnippetType.Link, "https://example.com"), new(".") { NoSpaceBefore = true }],
            Tags = [new("Presence", SnippetType.Tag)]
        });
        var received = SendBetweenTools(composed);
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);

        await connection.PostAsync(received.Posts);

        Assert.AreEqual("Read the guide (https://example.com).\n\n#Presence", PostsSentTo(server).Single().GetProperty("status").GetString());
    }

    private static ComposedThread SendBetweenTools(ComposedThread thread)
    {
        var path = Path.GetTempFileName();
        try
        {
            var response = new ThreadCompositionResponse { Threads = new() { [SocialNetwork.Mastodon] = thread } };
            File.WriteAllText(path, ThreadCompositionResponseOutputWriter.Encode(OutputFormat.JSON, response));
            return ThreadCompositionResponseInputReader.Decode(path).Threads[SocialNetwork.Mastodon];
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public async Task Images_AreUploadedInOrder_WithTheirAltText()
    {
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);
        CommonPostImage[] images = [CreateImage("the first – 😀"), CreateImage("the second")];

        await connection.PostAsync(CreatePost("Hello", images));

        var uploads = server.Requests.Where(r => r.Url.EndsWith("/media", StringComparison.Ordinal)).ToList();
        Assert.AreEqual("multipart/form-data", uploads[0].ContentType);
        Assert.Contains("the first – 😀", Encoding.UTF8.GetString(uploads[0].Body));
        Assert.Contains("Content-Type: image/png", Encoding.UTF8.GetString(uploads[0].Body));
        Assert.Contains("the second", Encoding.UTF8.GetString(uploads[1].Body));
        var sent = PostsSentTo(server).Single().GetProperty("media_ids").EnumerateArray().Select(id => id.GetString()).ToList();
        Assert.AreSequenceEqual(["image1", "image2"], sent);
        Assert.IsTrue(images.All(image => image.Uploaded));
    }

    [TestMethod]
    public async Task Image_StillProcessing_IsWaitedFor()
    {
        var server = CreateFakeServer(checksUntilReady: 3);
        var time = new InstantTime();
        await using var connection = await ConnectAsync(server, time);

        await connection.PostAsync(CreatePost("Hello", CreateImage()));

        Assert.HasCount(3, server.Requests.Where(r => r.Url.EndsWith("/api/v1/media/image1", StringComparison.Ordinal)));
        Assert.HasCount(4, time.Waits, "Before each check, and before the post");
        Assert.HasCount(1, PostsSentTo(server));
    }

    [TestMethod]
    public async Task Image_NeverReady_IsExplained_AndNothingIsPosted()
    {
        var server = CreateFakeServer(checksUntilReady: int.MaxValue);
        await using var connection = await ConnectAsync(server);
        var image = CreateImage();

        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.PostAsync(CreatePost("Hello", image)));

        Assert.AreEqual($"Mastodon is still processing an image after a minute: {Icon}. Try again later.", error.Message);
        Assert.IsEmpty(PostsSentTo(server));
        Assert.IsFalse(image.Uploaded);
    }

    [TestMethod]
    public async Task MissingImage_IsExplained_AndNothingIsPosted()
    {
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);

        var error = await Assert.ThrowsExactlyAsync<ArgumentException>(() => connection.PostAsync(CreatePost("Hello", CreateImage(address: "file:///missing.png"))));

        Assert.StartsWith("Image not found", error.Message);
        Assert.IsEmpty(PostsSentTo(server));
    }

    private const string Refusal = """{"error":"Validation failed: File is invalid"}""";

    private static bool IsUpload(SentRequest request) => request.Url.EndsWith("/api/v2/media", StringComparison.Ordinal);

    private static bool IsCheck(SentRequest request) => request.Url.Contains("/api/v1/media/");

    private static bool IsPost(SentRequest request) => request.Url.EndsWith("/statuses", StringComparison.Ordinal);

    private static bool HasImages(JsonElement post) => post.TryGetProperty("media_ids", out _);

    [TestMethod]
    [DataRow(413, "<html></html>", "413 Request Entity Too Large")]
    [DataRow(422, Refusal, "422 Validation failed: File is invalid")]
    [DataRow(500, """{"error":"Error processing thumbnail for uploaded media"}""", "500 Error processing thumbnail for uploaded media")]
    public async Task ImageRefusedAsItIsUploaded_IsLeftOutByItself_WithAWarning(int status, string body, string reason)
    {
        var uploads = 0;
        var server = CreateFakeServer(respond: request => IsUpload(request) && ++uploads == 1 ? ((HttpStatusCode)status, body) : null);
        await using var connection = await ConnectAsync(server, ifImageRefused: "skip");
        CommonPostImage[] images = [CreateImage(), CreateImage()];

        var posted = await connection.PostAsync(CreatePost("Hello", images));

        Assert.AreEqual("image1", PostsSentTo(server).Single().GetProperty("media_ids").EnumerateArray().Single().GetString());
        var warning = posted.Notifications.Single();
        Assert.AreEqual($"Image not posted: {Icon}. The server refused it. Mastodon refused: {reason}", warning.Message);
        Assert.AreEqual(NetworkPostNotificationSeverity.Warning, warning.Severity);
        Assert.AreSequenceEqual([false, true], images.Select(image => image.Uploaded));
    }

    /// <summary>Mastodon accepts some images, and then finds that it can't process them.</summary>
    [TestMethod]
    public async Task ImageThatCannotBeProcessed_IsLeftOut_WithAWarning()
    {
        var server = CreateFakeServer(checksUntilReady: 1, respond: request => IsCheck(request) ? (HttpStatusCode.UnprocessableEntity, Refusal) : null);
        await using var connection = await ConnectAsync(server, ifImageRefused: "skip");
        var image = CreateImage();

        var posted = await connection.PostAsync(CreatePost("Hello", image));

        Assert.IsFalse(HasImages(PostsSentTo(server).Single()));
        Assert.AreEqual($"Image not posted: {Icon}. The server refused it. Mastodon refused: 422 Validation failed: File is invalid", posted.Notifications.Single().Message);
        Assert.IsFalse(image.Uploaded);
    }

    /// <summary>It's a new post, so it needs a key of its own.</summary>
    [TestMethod]
    public async Task PostRefusedForItsImages_IsSentWithoutThem_WithAWarningForEach()
    {
        var server = CreateFakeServer(respond: request => IsPost(request) && HasImages(request.Json) ? (HttpStatusCode.UnprocessableEntity, Refusal) : null);
        await using var connection = await ConnectAsync(server, ifImageRefused: "skip");
        CommonPostImage[] images = [CreateImage(), CreateImage()];
        var first = await connection.PostAsync(CreatePost("first"));
        var post = CreatePostWithTag("my-tag", images);

        var posted = await connection.PostAsync(post, first);

        var sent = PostsSentTo(server);
        Assert.AreSequenceEqual([false, true, false], sent.Select(HasImages));
        Assert.AreEqual(sent[1].GetProperty("status").GetString(), sent[2].GetProperty("status").GetString());
        Assert.AreEqual("post1", sent[2].GetProperty("in_reply_to_id").GetString());
        Assert.HasCount(3, server.Requests.Where(IsPost).Select(request => request.IdempotencyKey).Distinct());
        var messages = posted.Notifications.Select(warning => warning.Message).ToList();
        var expected = $"Image not posted: {Icon}. The server refused this post's images. Mastodon refused: 422 Validation failed: File is invalid";
        Assert.AreSequenceEqual([expected, expected], messages.Take(2));
        Assert.StartsWith("Mastodon cuts the hashtag #my-tag short", messages.Last());
        Assert.IsFalse(images.Any(image => image.Uploaded));
    }

    /// <summary>The first try may have been posted, and its images are then refused because that post has them. Another post could be a repeat.</summary>
    [TestMethod]
    public async Task PostRefusedForItsImages_AfterALostReply_IsNotSentWithoutThem()
    {
        var posts = 0;
        var server = CreateFakeServer(respond: request => !IsPost(request) ? null
            : ++posts == 1 ? LoseConnection() : (HttpStatusCode.UnprocessableEntity, Refusal));
        await using var connection = await ConnectAsync(server, ifImageRefused: "skip");

        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.PostAsync(CreatePost("Hello", CreateImage())));

        Assert.StartsWith(Unclear, error.Message);
        Assert.AreSequenceEqual([true, true], PostsSentTo(server).Select(HasImages));
    }

    [TestMethod]
    [DataRow(null, "Hello", "upload", 422)]
    [DataRow("stop", "Hello", "upload", 422)]
    [DataRow("stop", "Hello", "check", 422)]
    [DataRow("stop", "Hello", "post", 422)]
    [DataRow("skip", "", "upload", 422)]
    [DataRow("skip", "", "check", 422)]
    [DataRow("skip", " ", "post", 422)]
    [DataRow("skip", "Hello", "upload", 401)]
    [DataRow("skip", "Hello", "upload", 403)]
    [DataRow("skip", "Hello", "upload", 429)]
    [DataRow("skip", "Hello", "upload", 503)]
    [DataRow("skip", "Hello", "upload", null)]
    [DataRow("skip", "Hello", "check", null)]
    [DataRow("skip", "Hello", "post", 429)]
    public async Task OtherFailures_StopThePost(string? setting, string text, string step, int? status)
    {
        Func<SentRequest, bool> fails = step switch { "upload" => IsUpload, "check" => IsCheck, _ => IsPost };
        var server = CreateFakeServer(checksUntilReady: 1, respond: request => !fails(request) ? null
            : status is { } code ? ((HttpStatusCode)code, Refusal) : LoseConnection());
        await using var connection = await ConnectAsync(server, ifImageRefused: setting);

        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.PostAsync(CreatePost(text, CreateImage())));

        Assert.AreEqual(status, (int?)error.StatusCode);
        Assert.HasCount(step == "post" ? 1 : 0, PostsSentTo(server));
    }

    /// <summary>It may have been posted, so it's only sent again as it was, with the key that stops Mastodon from repeating it.</summary>
    [TestMethod]
    [DynamicData(nameof(BriefFailures))]
    public async Task PostWithImagesThatKeepsFailing_IsNeverSentWithoutThem(Func<(HttpStatusCode, string)> fail)
    {
        var server = CreateFakeServer(respond: request => IsPost(request) ? fail() : null);
        await using var connection = await ConnectAsync(server, ifImageRefused: "skip");

        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.PostAsync(CreatePost("Hello", CreateImage())));

        Assert.StartsWith(Unclear, error.Message);
        Assert.AreSequenceEqual([true, true, true], PostsSentTo(server).Select(HasImages));
        Assert.HasCount(1, server.Requests.Where(IsPost).Select(request => request.IdempotencyKey).Distinct());
    }

    [TestMethod]
    public async Task ImageNeverReady_IsAnError_EvenIfImagesMayBeSkipped()
    {
        var server = CreateFakeServer(checksUntilReady: int.MaxValue);
        await using var connection = await ConnectAsync(server, ifImageRefused: "skip");

        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.PostAsync(CreatePost("Hello", CreateImage())));

        Assert.IsEmpty(PostsSentTo(server));
    }

    /// <summary>A post that was only added to hold extra images makes no sense without any. They're refused one by one, or with the post.</summary>
    [TestMethod]
    [DataRow(true, "The server refused it")]
    [DataRow(false, "The server refused this post's images")]
    public async Task ExtraImagesThatAreAllRefused_StopTheThread(bool asUploaded, string reason)
    {
        var server = CreateFakeServer(respond: request => (asUploaded ? IsUpload(request) : IsPost(request) && HasImages(request.Json))
            ? (HttpStatusCode.UnprocessableEntity, Refusal) : null);
        await using var connection = await ConnectAsync(server, ifImageRefused: "skip");

        var error = await Assert.ThrowsExactlyAsync<ThreadPostingException>(
            () => connection.PostAsync([CreatePost("Hello"), CreatePost("(continued...)", CreateImage(), CreateImage())]));

        var warning = $"Image not posted: {Icon}. {reason}. Mastodon refused: 422 Validation failed: File is invalid";
        Assert.AreEqual($"Posting stopped after 1 of 2 posts: This post was only for extra images, and none of them could be posted. {warning} {warning}", error.Message);
        Assert.HasCount(1, PostsSentTo(server).Where(post => !HasImages(post)));
    }

    /// <summary>The images weren't the problem, as it's refused without them too.</summary>
    [TestMethod]
    public async Task PostRefusedForAnotherReason_IsAnError()
    {
        var server = CreateFakeServer(respond: request => IsPost(request) ? (HttpStatusCode.UnprocessableEntity, Refusal) : null);
        await using var connection = await ConnectAsync(server, ifImageRefused: "skip");

        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.PostAsync(CreatePost("Hello", CreateImage())));

        Assert.AreSequenceEqual([true, false], PostsSentTo(server).Select(HasImages));
    }

    /// <summary>The image's own website fails, not Mastodon.</summary>
    [TestMethod]
    public async Task ImageThatCannotBeRead_IsAnError_EvenIfImagesMayBeSkipped()
    {
        using var site = new LocalServer();
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server, ifImageRefused: "skip");

        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.PostAsync(CreatePost("Hello", CreateImage(address: $"{site.Url}/picture-that-breaks"))));

        Assert.AreEqual(HttpStatusCode.InternalServerError, error.StatusCode);

        Assert.IsEmpty(PostsSentTo(server));
    }
}
