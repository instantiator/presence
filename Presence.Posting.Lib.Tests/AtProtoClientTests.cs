using System.Net;
using System.Security.Authentication;
using System.Text;
using System.Text.Json;
using Presence.Posting.Lib.Connections.AT;

namespace Presence.Posting.Lib.Tests;

[TestClass]
[TestCategory("Unit")]
public class AtProtoClientTests
{
    private const string SESSION_1 = """{"accessJwt":"access-1","refreshJwt":"refresh-1","handle":"test.example","did":"did:plc:test"}""";
    private const string SESSION_2 = """{"accessJwt":"access-2","refreshJwt":"refresh-2","handle":"test.example","did":"did:plc:test"}""";
    private const string CREATED = """{"uri":"at://did:plc:test/app.bsky.feed.post/key1","cid":"cid1"}""";
    private const string EXPIRED = """{"error":"ExpiredToken","message":"Token has expired"}""";
    private const string BLOB = """{"$type":"blob","ref":{"$link":"bafytest"},"mimeType":"image/png","size":3}""";

    private sealed record SentRequest(string Url, string? Authorization, string? ContentType, byte[] Body)
    {
        public JsonElement Json => JsonSerializer.Deserialize<JsonElement>(Body);
    }

    /// <summary>
    /// Stands in for the network: records each request, and answers using <paramref name="respond"/>.
    /// </summary>
    private sealed class FakeServer(Func<SentRequest, (HttpStatusCode, string)> respond) : HttpMessageHandler
    {
        public List<SentRequest> Requests { get; } = [];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var sent = new SentRequest(
                request.RequestUri!.ToString(),
                request.Headers.Authorization?.ToString(),
                request.Content?.Headers.ContentType?.MediaType,
                request.Content == null ? [] : await request.Content.ReadAsByteArrayAsync(cancellationToken));
            (HttpStatusCode status, string body) answer;
            lock (Requests)
            {
                Requests.Add(sent);
                answer = respond(sent);
            }
            return new HttpResponseMessage(answer.status) { Content = new StringContent(answer.body, Encoding.UTF8, "application/json") };
        }
    }

    private static async Task<(AtProtoClient, FakeServer)> SignInAsync(Func<SentRequest, (HttpStatusCode, string)> respond)
    {
        var server = new FakeServer(r => r.Url.EndsWith("createSession", StringComparison.Ordinal) ? (HttpStatusCode.OK, SESSION_1) : respond(r));
        var client = new AtProtoClient(new Uri("https://pds.example"), server);
        await client.SignInAsync("test.example", "secret-password");
        server.Requests.Clear();
        return (client, server);
    }

    /// <summary>Rejects the first token as expired, and accepts the refreshed one.</summary>
    private static (HttpStatusCode, string) ExpireFirstToken(SentRequest request, string success)
        => request.Url.EndsWith("refreshSession", StringComparison.Ordinal) ? (HttpStatusCode.OK, SESSION_2)
            : request.Authorization == "Bearer access-1" ? (HttpStatusCode.BadRequest, EXPIRED)
            : (HttpStatusCode.OK, success);

    private static AtPost CreatePost() => new("hello", new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc));

    [TestMethod]
    public async Task SignIn_SendsCredentials_AndStoresSession()
    {
        var server = new FakeServer(_ => (HttpStatusCode.OK, SESSION_1));
        using var client = new AtProtoClient(new Uri("https://pds.example"), server);

        var session = await client.SignInAsync("test.example", "secret-password");

        Assert.AreEqual("test.example", session.Handle);
        Assert.AreSame(session, client.Session);
        var request = server.Requests.Single();
        Assert.AreEqual("https://pds.example/xrpc/com.atproto.server.createSession", request.Url);
        Assert.IsNull(request.Authorization);
        Assert.AreEqual("test.example", request.Json.GetProperty("identifier").GetString());
        Assert.AreEqual("secret-password", request.Json.GetProperty("password").GetString());
    }

    [TestMethod]
    public async Task SignIn_Rejected_ThrowsWithoutCredentials()
    {
        var server = new FakeServer(_ => (HttpStatusCode.Unauthorized, """{"error":"AuthenticationRequired","message":"Invalid identifier or password"}"""));
        using var client = new AtProtoClient(new Uri("https://pds.example"), server);

        var ex = await Assert.ThrowsExactlyAsync<AuthenticationException>(() => client.SignInAsync("test.example", "secret-password"));

        Assert.AreEqual("401 AuthenticationRequired: Invalid identifier or password", ex.Message);
        Assert.DoesNotContain("secret-password", ex.ToString());
        Assert.IsNull(client.Session);
    }

    [TestMethod]
    public async Task CallBeforeSignIn_Throws()
    {
        using var client = new AtProtoClient(new Uri("https://pds.example"), new FakeServer(_ => (HttpStatusCode.OK, CREATED)));
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => client.CreatePostAsync(CreatePost()));
    }

    [TestMethod]
    public async Task CreatePost_PlainText_OmitsEmptyFields()
    {
        var (client, server) = await SignInAsync(_ => (HttpStatusCode.OK, CREATED));
        using var _ = client;

        var result = await client.CreatePostAsync(CreatePost());

        Assert.AreEqual(new AtRecordRef("at://did:plc:test/app.bsky.feed.post/key1", "cid1"), result);
        var request = server.Requests.Single();
        Assert.AreEqual("https://pds.example/xrpc/com.atproto.repo.createRecord", request.Url);
        Assert.AreEqual("Bearer access-1", request.Authorization);
        AssertJson("""
            {
                "repo": "did:plc:test", "collection": "app.bsky.feed.post", "validate": true,
                "record": { "$type": "app.bsky.feed.post", "text": "hello", "createdAt": "2026-01-02T03:04:05Z" }
            }
            """, request.Json);
    }

    [TestMethod]
    public async Task CreatePost_WithFacetsImageAndReply_MatchesSchema()
    {
        var (client, server) = await SignInAsync(_ => (HttpStatusCode.OK, CREATED));
        using var _ = client;
        var post = CreatePost() with
        {
            Facets =
            [
                new AtFacet(new AtByteSlice(0, 2), [AtFacetFeature.ForLink("https://instantiator.dev")]),
                new AtFacet(new AtByteSlice(2, 5), [AtFacetFeature.ForTag("test")]),
            ],
            Embed = new AtImagesEmbed([new AtImage(JsonSerializer.Deserialize<JsonElement>(BLOB), "alt text")]),
            Reply = new AtReply(new AtRecordRef("at://root", "cid-root"), new AtRecordRef("at://parent", "cid-parent")),
        };

        await client.CreatePostAsync(post);

        AssertJson($$"""
            {
                "$type": "app.bsky.feed.post", "text": "hello", "createdAt": "2026-01-02T03:04:05Z",
                "facets": [
                    { "index": { "byteStart": 0, "byteEnd": 2 }, "features": [{ "$type": "app.bsky.richtext.facet#link", "uri": "https://instantiator.dev" }] },
                    { "index": { "byteStart": 2, "byteEnd": 5 }, "features": [{ "$type": "app.bsky.richtext.facet#tag", "tag": "test" }] }
                ],
                "embed": { "$type": "app.bsky.embed.images", "images": [{ "image": {{BLOB}}, "alt": "alt text" }] },
                "reply": { "root": { "uri": "at://root", "cid": "cid-root" }, "parent": { "uri": "at://parent", "cid": "cid-parent" } }
            }
            """, server.Requests.Single().Json.GetProperty("record"));
    }

    [TestMethod]
    public async Task UploadBlob_ExpiredToken_ResendsTheSameImage()
    {
        var (client, server) = await SignInAsync(r => ExpireFirstToken(r, $$"""{"blob":{{BLOB}}}"""));
        using var _ = client;
        byte[] image = [1, 2, 3];

        var blob = await client.UploadBlobAsync(image, "image/png");

        AssertJson(BLOB, blob);
        var uploads = server.Requests.Where(r => r.Url.EndsWith("uploadBlob", StringComparison.Ordinal)).ToList();
        Assert.HasCount(2, uploads);
        foreach (var upload in uploads)
        {
            Assert.AreEqual("image/png", upload.ContentType);
            Assert.AreSequenceEqual(image, upload.Body);
        }
    }

    [TestMethod]
    public async Task ExpiredToken_RefreshesOnce_AndRetries()
    {
        var (client, server) = await SignInAsync(r => ExpireFirstToken(r, CREATED));
        using var _ = client;

        await client.CreatePostAsync(CreatePost());

        List<string?> expected = ["Bearer access-1", "Bearer refresh-1", "Bearer access-2"];
        Assert.AreSequenceEqual(expected, server.Requests.Select(r => r.Authorization));
        Assert.IsEmpty(server.Requests[1].Body);
        Assert.AreEqual("access-2", client.Session?.AccessJwt);
    }

    [TestMethod]
    public async Task ExpiredToken_ConcurrentCalls_RefreshOnlyOnce()
    {
        var (client, server) = await SignInAsync(r => ExpireFirstToken(r, CREATED));
        using var _ = client;

        await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => client.CreatePostAsync(CreatePost())));

        Assert.AreEqual(1, server.Requests.Count(r => r.Url.EndsWith("refreshSession", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task ExpiredToken_AfterRefresh_DoesNotLoop()
    {
        var (client, server) = await SignInAsync(r => r.Url.EndsWith("refreshSession", StringComparison.Ordinal)
            ? (HttpStatusCode.OK, SESSION_2)
            : (HttpStatusCode.BadRequest, EXPIRED));
        using var _ = client;

        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => client.CreatePostAsync(CreatePost()));

        Assert.HasCount(3, server.Requests);
    }

    [TestMethod]
    public async Task ExpiredToken_RefreshRejected_ThrowsWithoutTokens()
    {
        var (client, _) = await SignInAsync(_ => (HttpStatusCode.BadRequest, EXPIRED));
        using var __ = client;

        var ex = await Assert.ThrowsExactlyAsync<AuthenticationException>(() => client.CreatePostAsync(CreatePost()));

        Assert.DoesNotContain("access-1", ex.ToString());
        Assert.DoesNotContain("refresh-1", ex.ToString());
    }

    [TestMethod]
    [DataRow("""{"error":"InvalidRequest","message":"Record is invalid"}""", "com.atproto.repo.createRecord: 400 InvalidRequest: Record is invalid")]
    [DataRow("<html>Bad gateway</html>", "com.atproto.repo.createRecord: 400 BadRequest: Bad Request")]
    public async Task FailedCall_ThrowsWithStatusAndReason(string body, string expected)
    {
        var (client, _) = await SignInAsync(_ => (HttpStatusCode.BadRequest, body));
        using var __ = client;

        var ex = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => client.CreatePostAsync(CreatePost()));

        Assert.AreEqual(HttpStatusCode.BadRequest, ex.StatusCode);
        Assert.AreEqual(expected, ex.Message);
        Assert.DoesNotContain("access-1", ex.ToString());
    }

    [TestMethod]
    public async Task DeletePost_SendsCollectionAndKey()
    {
        var (client, server) = await SignInAsync(_ => (HttpStatusCode.OK, "{}"));
        using var _ = client;

        await client.DeletePostAsync("key1");

        var request = server.Requests.Single();
        Assert.AreEqual("https://pds.example/xrpc/com.atproto.repo.deleteRecord", request.Url);
        AssertJson("""{ "repo": "did:plc:test", "collection": "app.bsky.feed.post", "rkey": "key1" }""", request.Json);
    }

    [TestMethod]
    public void Session_ToString_HidesTokens()
        => Assert.AreEqual("AtSession { test.example }", new AtSession("access-1", "refresh-1", "test.example", "did:plc:test").ToString());

    private static void AssertJson(string expected, JsonElement actual)
        => Assert.IsTrue(JsonElement.DeepEquals(JsonSerializer.Deserialize<JsonElement>(expected), actual), $"Unexpected JSON: {actual}");
}
