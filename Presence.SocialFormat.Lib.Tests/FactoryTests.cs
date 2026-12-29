using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Networks.AT;
using Presence.SocialFormat.Lib.Networks.Console;
using Presence.SocialFormat.Lib.Networks.Discord;
using Presence.SocialFormat.Lib.Networks.Mastodon;
using Presence.SocialFormat.Lib.Networks.Slack;

namespace Presence.SocialFormat.Lib.Tests;

[TestClass]
[TestCategory("Unit")]
public class FactoryTests
{
    [TestMethod]
    public void ComposerFactory_Enumerates_AllSupportedNetworks()
    {
        var expected = Enum.GetValues<SocialNetwork>();
        CollectionAssert.AreEquivalent(expected, ComposerFactory.SupportedNetworks.ToList());
    }

    [TestMethod]
    [DataRow(SocialNetwork.Console, typeof(ConsoleThreadComposer))]
    [DataRow(SocialNetwork.AT, typeof(ATThreadComposer))]
    [DataRow(SocialNetwork.SlackWebhook, typeof(SlackThreadComposer))]
    [DataRow(SocialNetwork.Mastodon, typeof(MastodonThreadComposer))]
    [DataRow(SocialNetwork.DiscordWebhook, typeof(DiscordThreadComposer))]
    [DataRow(SocialNetwork.Slack, typeof(SlackAppThreadComposer))]
    public void ComposerFactory_CanCreate_ThreadComposer(SocialNetwork network, Type expectedType)
    {
        var composer = ComposerFactory.ForNetwork(network);
        Assert.IsInstanceOfType(composer, expectedType);
        Assert.AreEqual(network, composer.Identity.Network);
    }

    [TestMethod]
    public void ComposerFactory_CreatesNewComposer_EachTime()
        => Assert.AreNotSame(ComposerFactory.ForNetwork(SocialNetwork.Console), ComposerFactory.ForNetwork(SocialNetwork.Console));

    [TestMethod]
    public void ComposerFactory_UnsupportedNetwork_ThrowsNotSupportedException()
    {
        Assert.ThrowsExactly<NotSupportedException>(() => ComposerFactory.ForNetwork((SocialNetwork)999));
    }
}
