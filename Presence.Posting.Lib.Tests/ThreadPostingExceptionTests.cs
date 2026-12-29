using System.Net;
using Presence.Posting.Lib.Connections;
using Presence.Posting.Lib.Connections.AT;
using Presence.SocialFormat.Lib.Networks.AT;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Tests;

/// <summary>Threads that stop before every post is sent.</summary>
[TestClass]
[TestCategory("Unit")]
public class ThreadPostingExceptionTests
{
    private static readonly CommonPost[] Thread = Enumerable.Range(0, 4)
        .Select(i => new CommonPost(i, ATThreadComposer.AtPostRenderRules) { Message = [new SocialSnippet($"part {i}")] })
        .ToArray();

    /// <summary>Connects to a server that works normally, except for what <paramref name="onPost"/> does with the number of each post.</summary>
    private static async Task<(ATConnection, FakeServer)> Connect(Func<int, HttpStatusCode> onPost)
    {
        var posts = 0;
        var server = new FakeServer(request =>
        {
            if (request.Url.EndsWith("createSession", StringComparison.Ordinal)) { return (HttpStatusCode.OK, """{"accessJwt":"a","refreshJwt":"r","handle":"test.example","did":"did:plc:test"}"""); }
            if (!request.Url.EndsWith("createRecord", StringComparison.Ordinal)) { return (HttpStatusCode.OK, "{}"); }

            var number = ++posts;
            return (onPost(number), $$"""{"uri":"at://did:plc:test/app.bsky.feed.post/key{{number}}","cid":"cid{{number}}"}""");
        });
        var connection = new ATConnection(ATConnectionTests.CreateFakeATAccount(), server) { Time = new InstantTime() };
        await connection.ConnectAsync();
        return (connection, server);
    }

    private static List<string> Keys(IEnumerable<INetworkPostReference> posts) => posts.Select(post => ((ATPostReference)post).RKey).ToList();

    [TestMethod]
    public async Task Failure_ListsThePostsThatWereSent_SoTheyCanBeDeleted()
    {
        var (connection, server) = await Connect(number => number == 3 ? HttpStatusCode.BadGateway : HttpStatusCode.OK);
        await using var _ = connection;

        var error = await Assert.ThrowsExactlyAsync<ThreadPostingException>(() => connection.PostAsync(Thread));

        Assert.StartsWith("Posting stopped after 2 of 4 posts: ", error.Message);
        Assert.IsInstanceOfType<HttpRequestException>(error.InnerException);
        Assert.AreSequenceEqual(["key1", "key2"], Keys(error.Posted));

        await connection.DeletePostAsync(error.Posted[0]);
        Assert.AreEqual("key1", server.Requests.Last().Json.GetProperty("rkey").GetString());
    }

    [TestMethod]
    public async Task FailureOfTheFirstPost_ListsNone()
    {
        var (connection, _) = await Connect(_ => HttpStatusCode.BadRequest);
        await using var __ = connection;

        var error = await Assert.ThrowsExactlyAsync<ThreadPostingException>(() => connection.PostAsync(Thread));

        Assert.IsEmpty(error.Posted);
    }

    [TestMethod]
    public async Task Cancelling_LetsThePostBeingSentFinish_AndListsIt()
    {
        using var cancellation = new CancellationTokenSource();
        var (connection, server) = await Connect(number =>
        {
            if (number == 2) { cancellation.Cancel(); }
            return HttpStatusCode.OK;
        });
        await using var _ = connection;

        var error = await Assert.ThrowsExactlyAsync<ThreadPostingException>(() => connection.PostAsync(Thread, cancellation.Token));

        Assert.IsInstanceOfType<OperationCanceledException>(error.InnerException);
        Assert.AreSequenceEqual(["key1", "key2"], Keys(error.Posted));
        Assert.AreEqual(2, server.Requests.Count(request => request.Url.EndsWith("createRecord", StringComparison.Ordinal)));
    }

    [TestMethod]
    public async Task Cancelled_ConnectingPostingAndDeleting_SendNothing()
    {
        var (connection, server) = await Connect(_ => HttpStatusCode.OK);
        await using var _ = connection;
        var posted = await connection.PostAsync(Thread[0]);
        server.Requests.Clear();
        var cancelled = new CancellationToken(canceled: true);

        await Assert.ThrowsAsync<OperationCanceledException>(() => connection.PostAsync(Thread[1], cancellationToken: cancelled));
        await Assert.ThrowsAsync<OperationCanceledException>(() => connection.DeletePostAsync(posted, cancelled));
        await Assert.ThrowsAsync<OperationCanceledException>(() => connection.ConnectAsync(cancelled));

        Assert.IsEmpty(server.Requests);
    }
}
