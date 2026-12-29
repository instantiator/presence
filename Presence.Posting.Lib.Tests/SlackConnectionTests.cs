using System.Text.Json;
using Presence.Posting.Lib.Config;
using Presence.Posting.Lib.Connections;
using Presence.Posting.Lib.Connections.Slack;
using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Networks.Slack;
using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Tests;

namespace Presence.Posting.Lib.Tests;

[TestClass]
public class SlackConnectionTests
{
    [TestMethod]
    [TestCategory("Integration")]
    public void Environment_Contains_SlackWebhookConnectionConfig()
    {
        var env = Environment.GetEnvironmentVariables();
        try
        {
            var account = new SlackWebhookAccount("TEST2", new EnvironmentConfigReader(env)["TEST2"][SocialNetwork.SlackWebhook]);
            var (ok, errors) = account.Validate();
            Assert.IsTrue(ok, string.Join(", ", errors));
        }
        catch (Exception e)
        {
            // Report only the message: the environment holds credentials
            Assert.Fail(e.Message);
        }
    }

    [TestMethod]
    [TestCategory("Integration")]
    public async Task ConnectionFactory_Creates_SlackWebhookConnection()
    {
        var env = Environment.GetEnvironmentVariables();
        var environment = new EnvironmentConfigReader(env)["TEST2"][SocialNetwork.SlackWebhook];
        var connection = ConnectionFactory.CreateConnection("TEST2", SocialNetwork.SlackWebhook, environment);
        Assert.IsNotNull(connection);
        await connection.ConnectAsync();
        Assert.IsTrue(connection.Connected);
    }

    [OnlineTest(OnlineTestAttribute.Slack)]
    [TestCategory("Integration")]
    public async Task SlackWebhookConnection_Posts_Post()
    {
        var env = Environment.GetEnvironmentVariables();
        var environment = new EnvironmentConfigReader(env)["TEST2"][SocialNetwork.SlackWebhook];
        var connection = ConnectionFactory.CreateConnection("TEST2", SocialNetwork.SlackWebhook, environment);
        await connection.ConnectAsync();
        var post = new CommonPost(0, SlackThreadComposer.SlackPostRenderRules)
        {
            Message = [new SocialSnippet($"SlackWebhookConnection_Posts_Post: {DateTime.Now:O}")]
        };
        var result = await connection.PostAsync(post);
        Assert.IsTrue(result.Network == SocialNetwork.SlackWebhook);
        var resultAsSlack = (SlackWebhookPostReference)result;
        Assert.AreEqual(post, resultAsSlack.Origin);
    }

    /// <summary>For a person to check in Slack: both links should be clickable, "bold" bold, and <c>a &lt; b &amp; c</c> literal.</summary>
    [OnlineTest(OnlineTestAttribute.Slack)]
    [TestCategory("Integration")]
    public async Task SlackWebhookConnection_Posts_LinksAndFormatting()
    {
        var env = Environment.GetEnvironmentVariables();
        var environment = new EnvironmentConfigReader(env)["TEST2"][SocialNetwork.SlackWebhook];
        var connection = ConnectionFactory.CreateConnection("TEST2", SocialNetwork.SlackWebhook, environment);
        await connection.ConnectAsync();
        var post = new CommonPost(0, SlackThreadComposer.SlackPostRenderRules)
        {
            Message =
            [
                new SocialSnippet($"SlackWebhookConnection_Posts_LinksAndFormatting: {DateTime.Now:O}\n"),
                new SocialSnippet("an ordinary link", SnippetType.Link, "https://github.com/instantiator/presence"),
                new SocialSnippet("and a link with a query string", SnippetType.Link, "https://github.com/instantiator/presence/issues?q=is%3Aissue&sort=updated"),
                new SocialSnippet("with *bold* text, and a < b & c"),
            ]
        };
        var result = await connection.PostAsync(post);
        Assert.AreEqual(SocialNetwork.SlackWebhook, result.Network);
    }
}