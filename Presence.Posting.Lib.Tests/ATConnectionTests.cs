using System.Net;
using System.Text;
using Presence.Posting.Lib.Config;
using Presence.Posting.Lib.Connections;
using Presence.Posting.Lib.Connections.AT;
using Presence.Posting.Lib.Constants;
using Presence.Posting.Lib.Helpers;
using Presence.SocialFormat.Lib.IO.Text;
using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Networks.AT;
using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Tests;

namespace Presence.Posting.Lib.Tests;

[TestClass]
public class ATConnectionTests
{
    [TestMethod]
    [TestCategory("Integration")]
    public void Environment_Contains_ATConnectionConfig()
    {
        var env = Environment.GetEnvironmentVariables();
        var account = new ATAccount("TEST1", new EnvironmentConfigReader(env)["TEST1"][SocialNetwork.AT]);
        var (ok, errors) = account.Validate();
        Assert.IsTrue(ok, string.Join(", ", errors));
    }

    [OnlineTest(OnlineTestAttribute.Bluesky)]
    [TestCategory("Integration")]
    public async Task ConnectionFactory_Creates_ATConnection()
    {
        var env = Environment.GetEnvironmentVariables();
        var environment = new EnvironmentConfigReader(env)["TEST1"][SocialNetwork.AT];
        var connection = ConnectionFactory.CreateConnection("TEST1", SocialNetwork.AT, environment);
        Assert.IsNotNull(connection);
        await connection.ConnectAsync();
        Assert.IsTrue(connection.Connected);
    }

    [OnlineTest(OnlineTestAttribute.Bluesky)]
    [TestCategory("Integration")]
    public async Task ATConnection_Posts_Post()
    {
        var env = Environment.GetEnvironmentVariables();
        var environment = new EnvironmentConfigReader(env)["TEST1"][SocialNetwork.AT];
        var connection = ConnectionFactory.CreateConnection("TEST1", SocialNetwork.AT, environment);
        await connection.ConnectAsync();
        var post = new CommonPost(0, ATThreadComposer.AtPostRenderRules)
        {
            Message = [new SocialSnippet($"ATConnection_Posts_Post: {DateTime.Now:O}")]
        };
        var result = await connection.PostAsync(post);
        Assert.IsTrue(result.Network == SocialNetwork.AT);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.NetworkReferences["rkey"]));
        var resultAsAT = (ATPostReference)result;
        Assert.AreEqual(post, resultAsAT.Origin);
        Assert.IsNotNull(resultAsAT.Uri);
        Assert.IsFalse(string.IsNullOrWhiteSpace(resultAsAT.RKey));
        Assert.IsFalse(string.IsNullOrWhiteSpace(resultAsAT.Did));
    }

    [OnlineTest(OnlineTestAttribute.Bluesky)]
    [TestCategory("Integration")]
    public async Task ATConnection_Posts_Replies()
    {
        var env = Environment.GetEnvironmentVariables();
        var environment = new EnvironmentConfigReader(env)["TEST1"][SocialNetwork.AT];
        var connection = ConnectionFactory.CreateConnection("TEST1", SocialNetwork.AT, environment);
        await connection.ConnectAsync();
        var post0 = new CommonPost(0, ATThreadComposer.AtPostRenderRules) { Message = [new SocialSnippet($"ATConnection_Posts_Replies (part 1): {DateTime.Now:O}")] };
        var post1 = new CommonPost(1, ATThreadComposer.AtPostRenderRules) { Message = [new SocialSnippet($"ATConnection_Posts_Replies (part 2): {DateTime.Now:O}")] };

        var ref0 = await connection.PostAsync(post0);
        Assert.IsNotNull(ref0);
        Assert.IsFalse(string.IsNullOrWhiteSpace(ref0.NetworkReferences["rkey"]));

        var ref1 = await connection.PostAsync(post1, ref0);
        Assert.IsNotNull(ref1);
        Assert.IsFalse(string.IsNullOrWhiteSpace(ref1.NetworkReferences["rkey"]));
    }

    [OnlineTest(OnlineTestAttribute.Bluesky)]
    [TestCategory("Integration")]
    public async Task ATConnection_Posts_Thread()
    {
        var env = Environment.GetEnvironmentVariables();
        var environment = new EnvironmentConfigReader(env)["TEST1"][SocialNetwork.AT];
        var connection = ConnectionFactory.CreateConnection("TEST1", SocialNetwork.AT, environment);
        await connection.ConnectAsync();
        var thread = new[]
        {
            new CommonPost(0, ATThreadComposer.AtPostRenderRules) { Message = [new SocialSnippet($"ATConnection_Posts_Thread (part 1): {DateTime.Now:O}")] },
            new CommonPost(0, ATThreadComposer.AtPostRenderRules) { Message = [new SocialSnippet($"ATConnection_Posts_Thread (part 2): {DateTime.Now:O}")] },
        };
        var result = await PostOrCleanUp(connection, thread);
        Assert.AreEqual(thread.Length, result.Count());
        Assert.IsTrue(result.All(r => r.Network == SocialNetwork.AT));
        Assert.IsTrue(result.All(r => r.Origin != null));
        Assert.IsTrue(result.All(r => r is ATPostReference));
        Assert.IsTrue(result.All(r => ((ATPostReference)r).Cid != null));
        Assert.IsTrue(result.All(r => ((ATPostReference)r).Did != null));
        Assert.IsTrue(result.All(r => ((ATPostReference)r).Uri != null));
    }

    [OnlineTest(OnlineTestAttribute.Bluesky)]
    [TestCategory("Integration")]
    public async Task ATConnection_Posts_WithLinkAndTagFacets()
    {
        var env = Environment.GetEnvironmentVariables();
        var environment = new EnvironmentConfigReader(env)["TEST1"][SocialNetwork.AT];
        var connection = ConnectionFactory.CreateConnection("TEST1", SocialNetwork.AT, environment);
        await connection.ConnectAsync();
        var post = new CommonPost(0, ATThreadComposer.AtPostRenderRules)
        {
            Message =
            [
                new SocialSnippet($"ATConnection_Posts_WithLinkAndTagFacets: {DateTime.Now:O}"),
                new SocialSnippet($"instantiator", SnippetType.Link, "https://instantiator.dev"),
                new SocialSnippet($"test", SnippetType.Tag),
            ]
        };
        var result = await connection.PostAsync(post);
        Assert.IsFalse(string.IsNullOrWhiteSpace(result.NetworkReferences["rkey"]));
    }

    /// <summary>Deletes whatever was sent, if a thread is only partly posted.</summary>
    private static async Task<IEnumerable<INetworkPostReference>> PostOrCleanUp(INetworkConnection connection, IEnumerable<CommonPost> thread)
    {
        try
        {
            return await connection.PostAsync(thread);
        }
        catch (ThreadPostingException e)
        {
            foreach (var post in e.Posted) { await connection.DeletePostAsync(post); }
            throw;
        }
    }

    [TestMethod]
    [TestCategory("Unit")]
    public async Task ATConnection_PostsReplyWithImage_AndDeletes()
    {
        var server = CreateFakeATServer();
        await using var connection = new ATConnection(CreateFakeATAccount(), server) { Time = new InstantTime() };
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => connection.PostAsync(new CommonPost(0, ATThreadComposer.AtPostRenderRules)));
        Assert.IsTrue(await connection.ConnectAsync());
        Assert.AreEqual("test.example", connection.Author);

        var image = new CommonPostImage { SourceUrl = new Uri(Path.GetFullPath("SampleData/icon.png")).ToString(), AltText = "alt text" };
        var first = await connection.PostAsync(new CommonPost(0, ATThreadComposer.AtPostRenderRules) { Message = [new SocialSnippet("first")] });
        var second = await connection.PostAsync(new CommonPost(1, ATThreadComposer.AtPostRenderRules) { Message = [new SocialSnippet("second")], Images = [image] }, first);
        Assert.IsTrue(await connection.DeletePostAsync(second));

        Assert.IsTrue(server.Requests.All(r => r.Url.StartsWith("https://pds.example/xrpc/", StringComparison.Ordinal)));
        var records = server.Requests.Where(r => r.Url.EndsWith("createRecord", StringComparison.Ordinal)).Select(r => r.Json.GetProperty("record")).ToList();
        Assert.IsFalse(records[0].TryGetProperty("reply", out _));
        Assert.IsFalse(records[0].TryGetProperty("embed", out _));
        Assert.AreEqual("cid1", records[1].GetProperty("reply").GetProperty("parent").GetProperty("cid").GetString());
        Assert.AreEqual("alt text", records[1].GetProperty("embed").GetProperty("images")[0].GetProperty("alt").GetString());
        var upload = server.Requests.Single(r => r.Url.EndsWith("uploadBlob", StringComparison.Ordinal));
        Assert.AreEqual("image/png", upload.ContentType);
        Assert.AreSequenceEqual(await File.ReadAllBytesAsync("SampleData/icon.png"), upload.Body);
        Assert.AreEqual("key2", server.Requests.Last().Json.GetProperty("rkey").GetString());

        await connection.DisconnectAsync();
        Assert.IsFalse(connection.Connected);
    }

    [TestMethod]
    [TestCategory("Unit")]
    public async Task ATConnection_PostsThread_WithTheFirstPostAsEveryReplysRoot()
    {
        var server = CreateFakeATServer();
        await using var connection = new ATConnection(CreateFakeATAccount(), server) { Time = new InstantTime() };
        Assert.IsTrue(await connection.ConnectAsync());

        var thread = Enumerable.Range(0, 4)
            .Select(i => new CommonPost(i, ATThreadComposer.AtPostRenderRules) { Message = [new SocialSnippet($"part {i + 1}")] });
        await connection.PostAsync(thread);

        var replies = server.Requests
            .Where(r => r.Url.EndsWith("createRecord", StringComparison.Ordinal))
            .Skip(1)
            .Select(r => r.Json.GetProperty("record").GetProperty("reply"))
            .ToList();
        Assert.AreSequenceEqual(["cid1", "cid2", "cid3"], replies.Select(r => r.GetProperty("parent").GetProperty("cid").GetString()).ToList());
        Assert.AreSequenceEqual(["cid1", "cid1", "cid1"], replies.Select(r => r.GetProperty("root").GetProperty("cid").GetString()).ToList());
    }

    /// <summary>A server that signs anyone in, and numbers the posts it creates from 1.</summary>
    /// <param name="respond">Answers a request instead, unless it returns null.</param>
    internal static FakeServer CreateFakeATServer(Func<SentRequest, (HttpStatusCode, string)?>? respond = null)
    {
        var posted = 0;
        return new FakeServer(request => respond?.Invoke(request) ?? (HttpStatusCode.OK, request.Url.Split('.').Last() switch
        {
            "createSession" => """{"accessJwt":"access","refreshJwt":"refresh","handle":"test.example","did":"did:plc:test"}""",
            "uploadBlob" => """{"blob":{"$type":"blob","mimeType":"image/png"}}""",
            "createRecord" => $$"""{"uri":"at://did:plc:test/app.bsky.feed.post/key{{++posted}}","cid":"cid{{posted}}"}""",
            _ => "{}",
        }));
    }

    internal static ATAccount CreateFakeATAccount(string? ifImageRefused = null) => new("TEST1", new Dictionary<NetworkCredentialType, string?>
    {
        { NetworkCredentialType.AccountName, "test.example" },
        { NetworkCredentialType.AppPassword, "secret-password" },
        { NetworkCredentialType.Server, "pds.example" },
        { NetworkCredentialType.IfImageRefused, ifImageRefused },
    });

    private const string Icon = "file:///SampleData/icon.png";
    private const string TooBig = """{"error":"InvalidRequest","message":"blob too big"}""";

    private static CommonPostImage CreateImage(string address = Icon, string altText = "alt text") => new() { SourceUrl = address, AltText = altText };

    private static CommonPost CreatePost(string text, params CommonPostImage[] images)
        => new(0, ATThreadComposer.AtPostRenderRules) { Message = [new SocialSnippet(text)], Images = images };

    private static List<SentRequest> CallsTo(FakeServer server, string method)
        => [.. server.Requests.Where(request => request.Url.EndsWith(method, StringComparison.Ordinal))];

    private static bool HasImages(SentRequest request) => request.Json.GetProperty("record").TryGetProperty("embed", out _);

    private static async Task<ATConnection> ConnectAsync(FakeServer server, string? ifImageRefused)
    {
        var connection = new ATConnection(CreateFakeATAccount(ifImageRefused), server) { Time = new InstantTime() };
        await connection.ConnectAsync();
        return connection;
    }

    [TestMethod]
    [TestCategory("Unit")]
    [DataRow(400)]
    [DataRow(413)]
    [DataRow(415)]
    public async Task ImageRefusedAsItIsUploaded_IsLeftOutByItself_WithAWarning(int status)
    {
        var refused = false;
        var server = CreateFakeATServer(request =>
        {
            if (!request.Url.EndsWith("uploadBlob", StringComparison.Ordinal) || refused) { return null; }
            refused = true;
            return ((HttpStatusCode)status, TooBig);
        });
        await using var connection = await ConnectAsync(server, "skip");
        CommonPostImage[] images = [CreateImage(altText: "first"), CreateImage(altText: "second")];

        var posted = await connection.PostAsync(CreatePost("Hello", images));

        var sent = CallsTo(server, "createRecord").Single().Json.GetProperty("record").GetProperty("embed").GetProperty("images");
        Assert.AreEqual("second", sent.EnumerateArray().Single().GetProperty("alt").GetString());
        var warning = posted.Notifications.Single();
        Assert.AreEqual($"Image not posted: {Icon}. The server refused it. com.atproto.repo.uploadBlob: {status} InvalidRequest: blob too big", warning.Message);
        Assert.AreEqual(NetworkPostNotificationSeverity.Warning, warning.Severity);
        Assert.AreSequenceEqual([false, true], images.Select(image => image.Uploaded));
    }

    [TestMethod]
    [TestCategory("Unit")]
    public async Task PostRefusedForItsImages_IsSentWithoutThem_WithAWarningForEach()
    {
        var server = CreateFakeATServer(request
            => request.Url.EndsWith("createRecord", StringComparison.Ordinal) && HasImages(request) ? (HttpStatusCode.BadRequest, TooBig) : null);
        await using var connection = await ConnectAsync(server, "skip");
        CommonPostImage[] images = [CreateImage(), CreateImage()];
        var first = await connection.PostAsync(CreatePost("first"));

        var posted = await connection.PostAsync(CreatePost("Hello", images), first);

        var calls = CallsTo(server, "createRecord");
        Assert.AreSequenceEqual([false, true, false], calls.Select(HasImages));
        Assert.AreEqual("Hello", calls[2].Json.GetProperty("record").GetProperty("text").GetString());
        Assert.AreEqual("cid1", calls[2].Json.GetProperty("record").GetProperty("reply").GetProperty("parent").GetProperty("cid").GetString());
        var expected = $"Image not posted: {Icon}. The server refused this post's images. com.atproto.repo.createRecord: 400 InvalidRequest: blob too big";
        Assert.AreSequenceEqual([expected, expected], posted.Notifications.Select(warning => warning.Message));
        Assert.IsFalse(images.Any(image => image.Uploaded));
    }

    /// <summary>
    /// None of these is sent without its images. Without a status, the connection is lost.
    /// After a lost connection or a server error, the post may have been sent, so sending it again could post it twice.
    /// </summary>
    [TestMethod]
    [TestCategory("Unit")]
    [DataRow(null, "Hello", "uploadBlob", 413)]
    [DataRow("stop", "Hello", "uploadBlob", 413)]
    [DataRow("stop", "Hello", "createRecord", 400)]
    [DataRow("skip", "", "uploadBlob", 413)]
    [DataRow("skip", " ", "createRecord", 400)]
    [DataRow("skip", "Hello", "uploadBlob", 401)]
    [DataRow("skip", "Hello", "uploadBlob", 429)]
    [DataRow("skip", "Hello", "uploadBlob", 502)]
    [DataRow("skip", "Hello", "uploadBlob", null)]
    [DataRow("skip", "Hello", "createRecord", 429)]
    [DataRow("skip", "Hello", "createRecord", 500)]
    [DataRow("skip", "Hello", "createRecord", 504)]
    [DataRow("skip", "Hello", "createRecord", null)]
    public async Task OtherFailures_StopThePost(string? setting, string text, string method, int? status)
    {
        var server = CreateFakeATServer(request => !request.Url.EndsWith(method, StringComparison.Ordinal) ? null
            : status is { } code ? ((HttpStatusCode)code, TooBig) : throw new HttpRequestException("Connection lost"));
        await using var connection = await ConnectAsync(server, setting);

        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.PostAsync(CreatePost(text, CreateImage())));

        Assert.AreEqual(status, (int?)error.StatusCode);
        Assert.HasCount(method == "createRecord" ? 1 : 0, CallsTo(server, "createRecord"));
    }

    /// <summary>A post that was only added to hold extra images makes no sense without any. They're refused one by one, or with the post.</summary>
    [TestMethod]
    [TestCategory("Unit")]
    [DataRow("uploadBlob", "The server refused it")]
    [DataRow("createRecord", "The server refused this post's images")]
    public async Task ExtraImagesThatAreAllRefused_StopTheThread(string method, string reason)
    {
        var server = CreateFakeATServer(request => request.Url.EndsWith(method, StringComparison.Ordinal)
            && (method == "uploadBlob" || HasImages(request)) ? (HttpStatusCode.BadRequest, TooBig) : null);
        await using var connection = await ConnectAsync(server, "skip");

        var error = await Assert.ThrowsExactlyAsync<ThreadPostingException>(
            () => connection.PostAsync([CreatePost("Hello"), CreatePost("(continued...)", CreateImage(), CreateImage())]));

        var warning = $"Image not posted: {Icon}. {reason}. com.atproto.repo.{method}: 400 InvalidRequest: blob too big";
        Assert.AreEqual($"Posting stopped after 1 of 2 posts: This post was only for extra images, and none of them could be posted. {warning} {warning}", error.Message);
        Assert.HasCount(1, CallsTo(server, "createRecord").Where(request => !HasImages(request)));
    }

    [TestMethod]
    [TestCategory("Unit")]
    public async Task ExtraImages_ArePosted_IfOneIsAccepted()
    {
        var uploads = 0;
        var server = CreateFakeATServer(request
            => request.Url.EndsWith("uploadBlob", StringComparison.Ordinal) && ++uploads != 2 ? (HttpStatusCode.BadRequest, TooBig) : null);
        await using var connection = await ConnectAsync(server, "skip");

        var posted = await connection.PostAsync(CreatePost("(continued...)", CreateImage(), CreateImage(), CreateImage()));

        Assert.IsTrue(HasImages(CallsTo(server, "createRecord").Single()));
        Assert.HasCount(2, posted.Notifications);
    }

    [TestMethod]
    [TestCategory("Unit")]
    public async Task PostThatTimesOut_IsNotSentAgain()
    {
        var server = CreateFakeATServer(request
            => request.Url.EndsWith("createRecord", StringComparison.Ordinal) ? throw new TaskCanceledException("Timed out") : null);
        await using var connection = await ConnectAsync(server, "skip");

        await Assert.ThrowsExactlyAsync<TaskCanceledException>(() => connection.PostAsync(CreatePost("Hello", CreateImage())));

        Assert.HasCount(1, CallsTo(server, "createRecord"));
    }

    /// <summary>The images weren't the problem, as it's refused without them too.</summary>
    [TestMethod]
    [TestCategory("Unit")]
    public async Task PostRefusedForAnotherReason_IsAnError()
    {
        var server = CreateFakeATServer(request => request.Url.EndsWith("createRecord", StringComparison.Ordinal) ? (HttpStatusCode.BadRequest, "{}") : null);
        await using var connection = await ConnectAsync(server, "skip");

        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.PostAsync(CreatePost("Hello", CreateImage())));

        Assert.HasCount(2, CallsTo(server, "createRecord"));
    }

    [TestMethod]
    [TestCategory("Unit")]
    public async Task ImageOverTheLimit_IsLeftOutByItself_OrStopsThePost()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.png");
        try
        {
            var address = new Uri(path).ToString();
            var server = CreateFakeATServer();
            await using var skips = await ConnectAsync(server, "skip");
            await using var stops = await ConnectAsync(server, "stop");

            await File.WriteAllBytesAsync(path, new byte[2_000_000]);
            await stops.PostAsync(CreatePost("Just fits", CreateImage(address)));
            await File.WriteAllBytesAsync(path, new byte[2_000_001]);
            var posted = await skips.PostAsync(CreatePost("Hello", CreateImage(address), CreateImage()));
            var error = await Assert.ThrowsExactlyAsync<ArgumentException>(() => stops.PostAsync(CreatePost("Hello", CreateImage(address))));

            const string problem = "Bluesky accepts images of up to 2000000 bytes, and this has 2000001";
            Assert.AreEqual($"{problem}: {address}", error.Message);
            Assert.AreEqual($"Image not posted: {address}. {problem}.", posted.Notifications.Single().Message);
            Assert.HasCount(2, CallsTo(server, "uploadBlob"));
            Assert.HasCount(2, CallsTo(server, "createRecord"));
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    [TestCategory("Unit")]
    public async Task MissingImage_IsAnError_EvenIfImagesMayBeSkipped()
    {
        using var site = new LocalServer();
        var server = CreateFakeATServer();
        await using var connection = await ConnectAsync(server, "skip");

        await Assert.ThrowsExactlyAsync<ArgumentException>(() => connection.PostAsync(CreatePost("Hello", CreateImage($"{site.Url}/gone.png"))));

        Assert.IsEmpty(CallsTo(server, "createRecord"));
    }

    [TestMethod]
    [TestCategory("Unit")]
    public void ATConnection_IdentifiesFacets()
    {
        var connection = new ATConnection(new ATAccount("TEST1", new Dictionary<NetworkCredentialType, string?>()));
        var post = new CommonPost(0, ATThreadComposer.AtPostRenderRules)
        {
            Message =
            [
                new SocialSnippet($"ATConnection_Posts_WithLinkAndTagFacets: {DateTime.Now:O}"),
                new SocialSnippet($"instantiator", SnippetType.Link, "https://instantiator.dev"),
                new SocialSnippet($"test", SnippetType.Tag),
            ],
        };
        var facets = ATConnection.GetFacets(post);
        Assert.AreEqual(2, facets.Count);

        var linkFacet = facets.ElementAt(0);
        Assert.IsNotNull(linkFacet.Index);
        var prefix1 = $"ATConnection_Posts_WithLinkAndTagFacets: {DateTime.Now:O} ";
        Assert.AreEqual(Encoding.Default.GetBytes(prefix1).Length, linkFacet.Index.ByteStart);
        Assert.AreEqual(Encoding.Default.GetBytes(prefix1 + "instantiator").Length, linkFacet.Index.ByteEnd);
        Assert.IsNotNull(linkFacet.Features);
        Assert.AreEqual(1, linkFacet.Features.Count);
        Assert.AreEqual("app.bsky.richtext.facet#link", linkFacet.Features[0].Type);

        var tagFacet = facets.ElementAt(1);
        Assert.IsNotNull(tagFacet.Index);
        var prefix2 = $"ATConnection_Posts_WithLinkAndTagFacets: {DateTime.Now:O} instantiator ";
        Assert.AreEqual(Encoding.Default.GetBytes(prefix2).Length, tagFacet.Index.ByteStart);
        Assert.AreEqual(Encoding.Default.GetBytes(prefix2 + "#test").Length, tagFacet.Index.ByteEnd);
        Assert.IsNotNull(tagFacet.Features);
        Assert.AreEqual(1, tagFacet.Features.Count);
        Assert.AreEqual("app.bsky.richtext.facet#tag", tagFacet.Features[0].Type);
    }

    [TestMethod]
    [TestCategory("Unit")]
    [DataRow("Example")]
    [DataRow("#Example")]
    public void TagFacet_CoversTheHash_ButNamesTheTagWithoutIt(string tag)
    {
        var post = new CommonPost(0, ATThreadComposer.AtPostRenderRules) { Message = [new SocialSnippet("é"), new SocialSnippet(tag, SnippetType.Tag)] };

        var facet = ATConnection.GetFacets(post).Single();

        Assert.AreEqual("Example", facet.Features.Single().Tag);
        Assert.AreEqual("#Example", Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(post.ComposeText())[facet.Index.ByteStart..facet.Index.ByteEnd]));
    }

    [TestMethod]
    [TestCategory("Unit")]
    [DataRow("pds.example", "https://pds.example/")]
    [DataRow("https://pds.example", "https://pds.example/")]
    [DataRow("HTTPS://pds.example/", "https://pds.example/")]
    [DataRow("localhost:2583", "https://localhost:2583/")]
    [DataRow(" ", "https://bsky.social/")]
    [DataRow(null, "https://bsky.social/")]
    public void Server_MayBeANameOrAnAddress(string? server, string expected)
        => Assert.AreEqual(expected, ATConnection.Server(AccountOn(server)).ToString());

    [TestMethod]
    [TestCategory("Unit")]
    [DataRow("http://pds.example")]
    [DataRow("my server")]
    [DataRow("https://")]
    public void Server_ThatIsInvalid_IsExplained(string server)
    {
        var error = Assert.ThrowsExactly<ArgumentException>(() => ATConnection.Server(AccountOn(server)));

        Assert.AreEqual("Invalid credential: Server. It should be the name of a server, eg. bsky.social", error.Message);
    }

    private static ATAccount AccountOn(string? server) => new("TEST1", new Dictionary<NetworkCredentialType, string?> { [NetworkCredentialType.Server] = server });

    [TestMethod]
    [TestCategory("Unit")]
    public void LinkFacet_LeavesOutThePunctuationAroundIt()
    {
        var post = new CommonPost(0, ATThreadComposer.AtPostRenderRules)
        {
            Message = new MarkdownFormatParser().ToRequest("😀 é ([docs](https://example.com)).").Message
        };

        var index = ATConnection.GetFacets(post).Single().Index;

        Assert.AreEqual("😀 é (docs).", post.ComposeText());
        Assert.AreEqual("docs", Encoding.UTF8.GetString(Encoding.UTF8.GetBytes(post.ComposeText())[index.ByteStart..index.ByteEnd]));
    }

    [TestMethod]
    [TestCategory("Unit")]
    public async Task Image_FromAWebAddressWithoutAnExtension_UsesTheSitesType()
    {
        using var site = new LocalServer();
        var server = CreateFakeATServer();
        await using var connection = new ATConnection(CreateFakeATAccount(), server) { Time = new InstantTime() };
        await connection.ConnectAsync();

        await connection.PostAsync(CreatePost("Hello", CreateImage($"{site.Url}/picture")));

        Assert.AreEqual("image/png", CallsTo(server, "uploadBlob").Single().ContentType);
    }

    [OnlineTest(OnlineTestAttribute.Bluesky, OnlineTestAttribute.Website)]
    [TestCategory("Integration")]
    [DataRow("https://instantiator.dev/presence/images/icon.png", "Presence icon (url)")]
    [DataRow("file:///SampleData/icon.png", "Presence icon (file)")]
    [DataRow("file:/SampleData/icon.png", "Presence icon (file)")]
    public async Task ATConnection_UploadsImage(string uri, string alt)
    {
        var env = Environment.GetEnvironmentVariables();
        var environment = new EnvironmentConfigReader(env)["TEST1"][SocialNetwork.AT];
        var connection = ConnectionFactory.CreateConnection("TEST1", SocialNetwork.AT, environment) as ATConnection;
        Assert.IsNotNull(connection);
        await connection.ConnectAsync();
        var image = new CommonPostImage
        {
            SourceUrl = uri,
            AltText = alt,
        };

        var post = new CommonPost(0, ATThreadComposer.AtPostRenderRules)
        {
            Message =
            [
                new SocialSnippet($"ATConnection_UploadsImage: {DateTime.Now:O}"),
                new SocialSnippet($"From path: {uri}"),
                new SocialSnippet("Icon courtesy of:"),
                new SocialSnippet("icons8.com", SnippetType.Link, "https://icons8.com"),
            ],
            Images = [image],
        };
        var images = await Task.WhenAll(post.Images.Select(async i =>
        {
            var (data, mimeType) = await i.ReadAsync(CancellationToken.None);
            return await connection.UploadImage(i, data, mimeType);
        }));
        Assert.IsTrue(image.Uploaded);
        Assert.IsNotNull(images);
        Assert.AreEqual(post.Images.Count, images.Length);

        var atPost = new AtPost(post.ComposeText(), DateTime.UtcNow)
        {
            Facets = ATConnection.GetFacets(post),
            Embed = new AtImagesEmbed(images),
        };

        var response = await connection.AtPostAsync(atPost);
        Assert.IsFalse(string.IsNullOrWhiteSpace(new ATPostReference(response.Uri, response.Cid, "server", "handle").RKey));
    }
}