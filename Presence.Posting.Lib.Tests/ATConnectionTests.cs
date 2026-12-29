using System.Net;
using System.Text;
using Presence.Posting.Lib.Config;
using Presence.Posting.Lib.Connections;
using Presence.Posting.Lib.Connections.AT;
using Presence.Posting.Lib.Constants;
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
    internal static FakeServer CreateFakeATServer()
    {
        var posted = 0;
        return new FakeServer(request => (HttpStatusCode.OK, request.Url.Split('.').Last() switch
        {
            "createSession" => """{"accessJwt":"access","refreshJwt":"refresh","handle":"test.example","did":"did:plc:test"}""",
            "uploadBlob" => """{"blob":{"$type":"blob","mimeType":"image/png"}}""",
            "createRecord" => $$"""{"uri":"at://did:plc:test/app.bsky.feed.post/key{{++posted}}","cid":"cid{{posted}}"}""",
            _ => "{}",
        }));
    }

    internal static ATAccount CreateFakeATAccount() => new("TEST1", new Dictionary<NetworkCredentialType, string?>
    {
        { NetworkCredentialType.AccountName, "test.example" },
        { NetworkCredentialType.AppPassword, "secret-password" },
        { NetworkCredentialType.Server, "pds.example" },
    });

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
    public async Task UploadImage_FromAWebAddressWithoutAnExtension_UsesTheSitesType()
    {
        using var site = new LocalServer();
        var server = CreateFakeATServer();
        await using var connection = new ATConnection(CreateFakeATAccount(), server) { Time = new InstantTime() };
        await connection.ConnectAsync();

        await connection.UploadImage(new CommonPostImage { SourceUrl = $"{site.Url}/picture", AltText = "alt text" });

        Assert.AreEqual("image/png", server.Requests.Last().ContentType);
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
        var images = await Task.WhenAll(post.Images.Select(async i => await connection.UploadImage(i)));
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