using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Presence.Posting.Lib.Connections.Slack;
using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Networks.Slack;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Tests;

[TestClass]
[TestCategory("Unit")]
public class SlackWebhookConnectionTests
{
    private static string FreeLocalUrl()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/";
    }

    /// <summary>Starts a stand-in for the webhook on this machine.</summary>
    private static HttpListener StartWebhook(string url)
    {
        var webhook = new HttpListener();
        webhook.Prefixes.Add(url);
        webhook.Start();
        return webhook;
    }

    private static async Task<SlackWebhookConnection> ConnectTo(string webhookUrl)
    {
        var connection = new SlackWebhookConnection(new SlackWebhookAccount("TEST", new Dictionary<NetworkCredentialType, string?>
        {
            { NetworkCredentialType.IncomingWebhookUrl, webhookUrl }
        }));
        await connection.ConnectAsync();
        return connection;
    }

    private static CommonPost CreatePost(params SocialSnippet[] message)
        => new(0, SlackThreadComposer.SlackPostRenderRules) { Message = message };

    [TestMethod]
    public async Task Post_SendsOnlyTheMrkdwnText()
    {
        var url = FreeLocalUrl();
        using var webhook = StartWebhook(url);
        var connection = await ConnectTo(url);

        var posting = connection.PostAsync(CreatePost(new("a < b"), new("here", SnippetType.Link, "https://example.com/?a=1&b=2")));
        var request = await webhook.GetContextAsync().WaitAsync(TimeSpan.FromSeconds(10));
        var body = await JsonSerializer.DeserializeAsync<JsonElement>(request.Request.InputStream);
        request.Response.Close();
        await posting;

        var sent = body.EnumerateObject().Single();
        Assert.AreEqual("text", sent.Name);
        Assert.AreEqual("a &lt; b <https://example.com/?a=1&amp;b=2|here>", sent.Value.GetString());
    }

    [TestMethod]
    public async Task FailedPost_GivesSlacksReason_WithoutTheWebhookAddress()
    {
        var url = FreeLocalUrl();
        using var webhook = StartWebhook(url);
        var connection = await ConnectTo($"{url}services/SECRET");

        var posting = connection.PostAsync(CreatePost(new SocialSnippet("Hello")));
        var request = await webhook.GetContextAsync().WaitAsync(TimeSpan.FromSeconds(10));
        request.Response.StatusCode = (int)HttpStatusCode.NotFound;
        request.Response.Close("no_service"u8.ToArray(), willBlock: true);

        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => posting);
        Assert.AreEqual("Posting to Slack failed: NotFound no_service", error.Message);
        Assert.AreEqual(HttpStatusCode.NotFound, error.StatusCode);
        Assert.DoesNotContain("SECRET", error.ToString());
    }

    [TestMethod]
    public async Task FailedPost_HidesTheWebhookAddress_IfThePageQuotesIt()
    {
        var url = FreeLocalUrl();
        using var webhook = StartWebhook(url);
        var connection = await ConnectTo($"{url}services/SECRET");

        var posting = connection.PostAsync(CreatePost(new SocialSnippet("Hello")));
        var request = await webhook.GetContextAsync().WaitAsync(TimeSpan.FromSeconds(10));
        request.Response.StatusCode = (int)HttpStatusCode.BadGateway;
        request.Response.Close("No answer from /services/SECRET"u8.ToArray(), willBlock: true);

        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => posting);
        Assert.AreEqual("Posting to Slack failed: BadGateway No answer from (webhook)", error.Message);
    }

    [TestMethod]
    public async Task UnreachableWebhook_HidesItsAddress()
    {
        var connection = await ConnectTo($"{FreeLocalUrl()}services/SECRET");

        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.PostAsync(CreatePost(new SocialSnippet("Hello"))));

        Assert.DoesNotContain("SECRET", error.ToString());
    }

    [TestMethod]
    public async Task PostBeforeConnecting_IsExplained()
    {
        var connection = await ConnectTo(FreeLocalUrl());
        await connection.DisconnectAsync();

        Assert.IsFalse(connection.Connected);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => connection.PostAsync(CreatePost(new SocialSnippet("Hello"))));
    }
}
