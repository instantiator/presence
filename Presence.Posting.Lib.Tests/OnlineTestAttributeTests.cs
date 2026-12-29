using System.Net;
using System.Security.Authentication;
using Presence.Posting.Lib.Connections;
using Presence.Posting.Lib.Connections.AT;
using Presence.SocialFormat.Lib.Helpers;
using Presence.SocialFormat.Lib.Networks.AT;
using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Tests;

namespace Presence.Posting.Lib.Tests;

/// <summary>
/// Whether an integration test's failure is a warning (an outage), or a fault in our code.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class OnlineTestAttributeTests
{
    /// <summary>Signs in and posts a thread to a server that gives one kind of request an error, and returns what was raised.</summary>
    private static async Task<Exception> PostWithError(string failingRequest, HttpStatusCode status)
    {
        var server = new FakeServer(request => request.Url.EndsWith(failingRequest, StringComparison.Ordinal)
            ? (status, "{}")
            : (HttpStatusCode.OK, """{"accessJwt":"a","refreshJwt":"r","handle":"test.example","did":"did:plc:test"}"""));
        await using var connection = new ATConnection(ATConnectionTests.CreateFakeATAccount(), server);

        return await Assert.ThrowsAsync<Exception>(async () =>
        {
            await connection.ConnectAsync();
            await connection.PostAsync([new CommonPost(0, ATThreadComposer.AtPostRenderRules) { Message = [new SocialSnippet("Hello")] }]);
        });
    }

    [TestMethod]
    [DataRow("createSession", HttpStatusCode.ServiceUnavailable, true)]
    [DataRow("createRecord", HttpStatusCode.BadGateway, true)]
    [DataRow("createSession", HttpStatusCode.Unauthorized, false)]
    [DataRow("createRecord", HttpStatusCode.BadRequest, false)]
    [DataRow("createRecord", HttpStatusCode.TooManyRequests, false)]
    public async Task OnlyServerErrors_AreOutages(string failingRequest, HttpStatusCode status, bool expected)
    {
        using var site = new LocalServer();
        var error = await PostWithError(failingRequest, status);

        Assert.AreEqual(expected, await OnlineTestAttribute.IsOutageAsync(error, $"{site.Url}/page"));
    }

    [TestMethod]
    public async Task RefusedSignIn_IsStillAnAuthenticationError()
        => Assert.IsInstanceOfType<AuthenticationException>(await PostWithError("createSession", HttpStatusCode.Unauthorized));

    [TestMethod]
    public async Task UnreachableAddress_IsAnOutage_OnlyIfTheSiteIsUnavailable()
    {
        using var available = new LocalServer();
        string unavailable;
        using (var closed = new LocalServer()) { unavailable = closed.Url; }

        var error = await Assert.ThrowsAsync<HttpRequestException>(() => new Uri(unavailable).GetMetadataAsync());

        Assert.IsTrue(await OnlineTestAttribute.IsOutageAsync(error, unavailable));
        Assert.IsTrue(await OnlineTestAttribute.IsOutageAsync(error, available.Url, unavailable));
        Assert.IsFalse(await OnlineTestAttribute.IsOutageAsync(error, available.Url), "Our code asked for the wrong address");
    }

    [TestMethod]
    public async Task Timeout_IsAnOutage()
    {
        using var site = new LocalServer();
        using var http = new HttpClient(new SilentServer()) { Timeout = TimeSpan.FromMilliseconds(10) };

        var error = await Assert.ThrowsAsync<TaskCanceledException>(() => http.GetAsync(site.Url));

        Assert.IsTrue(await OnlineTestAttribute.IsOutageAsync(error, site.Url));
    }

    [TestMethod]
    public async Task WrongResult_IsNotAnOutage()
    {
        using var site = new LocalServer();
        var error = Assert.ThrowsExactly<AssertFailedException>(() => Assert.Fail("The result was wrong"));

        Assert.IsFalse(await OnlineTestAttribute.IsOutageAsync(error, site.Url));
    }

    /// <summary>Never answers.</summary>
    private sealed class SilentServer : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            throw new InvalidOperationException("Should have been cancelled");
        }
    }
}
