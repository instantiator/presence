using System.Net;
using System.Security.Authentication;
using System.Text;
using System.Text.Json;
using Presence.Posting.Lib.Connections.Mastodon;
using Presence.Posting.Lib.Connections.Slack;
using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Constants;
using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.IO;
using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Networks.Mastodon;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Tests;

[TestClass]
[TestCategory("Unit")]
public class MastodonConnectionTests
{
    private const string Token = "secret-token";
    private const string Icon = "file:///SampleData/icon.png";

    internal static MastodonAccount CreateFakeAccount(string server = "mastodon.example") => new("TEST3", new Dictionary<NetworkCredentialType, string?>
    {
        [NetworkCredentialType.Server] = server,
        [NetworkCredentialType.AccessToken] = Token
    });

    /// <summary>A server that accepts any account, and numbers its posts and images from 1.</summary>
    /// <param name="checksUntilReady">How many times to say that an image is still being processed.</param>
    internal static FakeServer CreateFakeServer(int checksUntilReady = 0)
    {
        var posts = 0;
        var images = 0;
        return new FakeServer(request => (HttpStatusCode.OK, request switch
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

    private static async Task<MastodonConnection> ConnectAsync(FakeServer server, InstantTime? time = null)
    {
        var connection = new MastodonConnection(CreateFakeAccount(), server) { Time = time ?? new InstantTime() };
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

    /// <summary>So that Mastodon uses the account's own default for who sees the post.</summary>
    [TestMethod]
    public async Task PlainPost_SendsOnlyItsText()
    {
        var server = CreateFakeServer();
        await using var connection = await ConnectAsync(server);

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
    [DataRow(502, "<html></html>", "Mastodon refused: 502 Bad Gateway")]
    [DataRow(403, """{"error":"This action is outside the authorized scopes"}""",
        "Mastodon refused: 403 This action is outside the authorized scopes. The application needs these permissions: profile, write:media, write:statuses. After changing them, copy the new access token.")]
    public async Task FailedPost_SaysWhy(int status, string body, string expected)
    {
        await using var connection = await ConnectAsync(CreateServerThatRefuses((HttpStatusCode)status, body));

        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.PostAsync(CreatePost()));

        Assert.AreEqual(expected, error.Message);
        Assert.AreEqual((HttpStatusCode)status, error.StatusCode);
    }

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
}
