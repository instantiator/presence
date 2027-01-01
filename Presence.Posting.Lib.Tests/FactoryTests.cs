using Presence.Posting.Lib.Config;
using Presence.Posting.Lib.Connections;
using Presence.Posting.Lib.Connections.AT;
using Presence.Posting.Lib.Connections.Console;
using Presence.Posting.Lib.Connections.Discord;
using Presence.Posting.Lib.Connections.Mastodon;
using Presence.Posting.Lib.Connections.Slack;
using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Config;
using Presence.SocialFormat.Lib.Networks;

namespace Presence.Posting.Lib.Tests;

[TestClass]
[TestCategory("Unit")]
public class FactoryTests
{
    private static readonly Dictionary<string, string> config = new()
    {
        ["PRESENCE_ACCOUNTS"] = "TEST0,TEST1,TEST2,TEST3,TEST4",
        ["TEST0_Console_PrintPrefix"] = "Console>",
        ["TEST1_AT_AccountName"] = "presence-lib-test.bsky.social",
        ["TEST1_AT_AppPassword"] = "app-password-goes-here",
        ["TEST2_SlackWebhook_IncomingWebhookUrl"] = "https://hooks.slack.com/services/XXXXXXXXX/XXXXXXXXX/XXXXXXXXXXXXXXXXXXXXXXXX",
        ["TEST2_Slack_BotToken"] = "bot-token-goes-here",
        ["TEST2_Slack_Channel"] = "announcements",
        ["TEST3_Mastodon_Server"] = "mastodon.social",
        ["TEST3_Mastodon_AccessToken"] = "access-token-goes-here",
        ["TEST4_DiscordWebhook_IncomingWebhookUrl"] = "https://discord.com/api/webhooks/123/token-goes-here"
    };

    [TestMethod]
    public void ConnectionFactory_Enumerates_AllSupportedNetworks()
    {
        var expected = Enum.GetValues<SocialNetwork>();
        CollectionAssert.AreEquivalent(expected, ConnectionFactory.SupportedNetworks.ToList());
    }

    [TestMethod]
    [DataRow("TEST0", SocialNetwork.Console, typeof(ConsoleConnection))]
    [DataRow("TEST1", SocialNetwork.AT, typeof(ATConnection))]
    [DataRow("TEST2", SocialNetwork.SlackWebhook, typeof(SlackWebhookConnection))]
    [DataRow("TEST2", SocialNetwork.Slack, typeof(SlackConnection))]
    [DataRow("TEST3", SocialNetwork.Mastodon, typeof(MastodonConnection))]
    [DataRow("TEST4", SocialNetwork.DiscordWebhook, typeof(DiscordWebhookConnection))]
    public void ConnectionFactory_CanCreate_Connection(string prefix, SocialNetwork network, Type expectedType)
    {
        var env = new EnvironmentConfigReader(config);
        var connection = ConnectionFactory.CreateConnection(prefix, network, env[prefix][network]);
        Assert.IsNotNull(connection, $"ConnectionFactory could not create an INetworkConnection for: {network}");
        Assert.IsInstanceOfType(connection, expectedType);
        Assert.AreEqual(network, connection.Network);
        Assert.IsFalse(connection.Connected);
    }

    /// <summary>Gives each network every setting in the formatting library's list. Each has to be known here too.</summary>
    [TestMethod]
    public void EverySetting_IsAccepted_ByItsNetworks()
    {
        foreach (var network in Enum.GetValues<SocialNetwork>())
        {
            var settings = SettingTypes.For(network).ToDictionary(type => Enum.Parse<NetworkCredentialType>(type.Name), type => (string?)(type.Values.Count > 0 ? type.Values[0] : "300"));

            Assert.AreEqual(network, ConnectionFactory.CreateConnection("TEST", network, settings).Network);
        }
        Assert.AreSequenceEqual(Enum.GetNames<NetworkCredentialType>().Order(), SettingTypes.All.Select(type => type.Name).Distinct().Order());
    }

    [TestMethod]
    public void WrongValue_IsExplained_WithoutIt()
    {
        var error = Assert.ThrowsExactly<ArgumentException>(() => ConnectionFactory.CreateConnections(new Dictionary<string, string>(config) { ["TEST3_Mastodon_Visibility"] = "SECRET" }));

        Assert.AreEqual("TEST3_Mastodon_Visibility isn't valid. Use one of: public, quiet-public, followers", error.Message);
    }

    [TestMethod]
    public void ConnectionFactory_UnsupportedNetwork_ThrowsNotSupportedException()
    {
        var credentials = new Dictionary<NetworkCredentialType, string?>();
        Assert.ThrowsExactly<NotSupportedException>(() => ConnectionFactory.CreateConnection("TEST", (SocialNetwork)999, credentials));
    }

    [TestMethod]
    public void ConnectionFactory_CredentialForAnotherNetwork_ThrowsOriginalError()
    {
        var credentials = new Dictionary<NetworkCredentialType, string?>
        {
            [NetworkCredentialType.PrintPrefix] = "TEST> "
        };
        var ex = Assert.ThrowsExactly<ArgumentException>(() => ConnectionFactory.CreateConnection("TEST", SocialNetwork.AT, credentials));
        Assert.Contains("PrintPrefix", ex.Message);
    }
}
