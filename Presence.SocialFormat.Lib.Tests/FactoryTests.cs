using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Networks.AT;
using Presence.SocialFormat.Lib.Networks.Console;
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
    public void ComposerFactory_CanCreate_AllThreadComposers()
    {
        foreach (var network in Enum.GetValues<SocialNetwork>())
        {
            var first = ComposerFactory.ForNetwork(network);
            var second = ComposerFactory.ForNetwork(network);

            Assert.IsNotNull(first, $"ComposerFactory could not create an IThreadComposer for: {network}");
            Assert.AreEqual(network, first.Identity.Network);
            Assert.AreNotSame(first, second);
        }

        Assert.IsInstanceOfType<ConsoleThreadComposer>(ComposerFactory.ForNetwork(SocialNetwork.Console));
        Assert.IsInstanceOfType<ATThreadComposer>(ComposerFactory.ForNetwork(SocialNetwork.AT));
        Assert.IsInstanceOfType<SlackThreadComposer>(ComposerFactory.ForNetwork(SocialNetwork.SlackWebhook));
    }

    [TestMethod]
    public void ComposerFactory_UnsupportedNetwork_ThrowsNotSupportedException()
    {
        Assert.ThrowsExactly<NotSupportedException>(() => ComposerFactory.ForNetwork((SocialNetwork)999));
    }
}
