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

    /// <summary>Stands in for the webhook on this machine, so that the real request body can be read.</summary>
    [TestMethod]
    public async Task Post_SendsOnlyTheMrkdwnText()
    {
        var url = FreeLocalUrl();
        using var webhook = new HttpListener();
        webhook.Prefixes.Add(url);
        webhook.Start();
        var connection = new SlackWebhookConnection(new SlackWebhookAccount("TEST", new Dictionary<NetworkCredentialType, string?>
        {
            { NetworkCredentialType.IncomingWebhookUrl, url }
        }));
        await connection.ConnectAsync();
        var post = new CommonPost(0, SlackThreadComposer.SlackPostRenderRules)
        {
            Message = [new("a < b"), new("here", SnippetType.Link, "https://example.com/?a=1&b=2")]
        };

        var posting = connection.PostAsync(post);
        var request = await webhook.GetContextAsync().WaitAsync(TimeSpan.FromSeconds(10));
        var body = await JsonSerializer.DeserializeAsync<JsonElement>(request.Request.InputStream);
        request.Response.Close();
        await posting;

        var sent = body.EnumerateObject().Single();
        Assert.AreEqual("text", sent.Name);
        Assert.AreEqual("a &lt; b <https://example.com/?a=1&amp;b=2|here>", sent.Value.GetString());
    }
}
