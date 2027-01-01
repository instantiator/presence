using System.Text.Json;
using Presence.SocialFormat.Lib.Config;
using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Thread.Builder;

namespace Presence.SocialFormat.Lib.Tests;

/// <summary>
/// Checks the example for each network, eg. <c>config/mastodon.example.json</c>, which people copy and fill in.
///
/// If one of these fails, a network or a setting was added without adding it to the examples.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class ExampleConfigTests
{
    private static IEnumerable<SocialNetwork> Networks => Enum.GetValues<SocialNetwork>();

    private static string PathOf(SocialNetwork network) => Path.Combine("config", $"{network}.example.json".ToLowerInvariant());

    /// <summary>The settings in a network's example. It has one account, which has only that network.</summary>
    private static JsonElement SettingsIn(SocialNetwork network)
        => JsonSerializer.Deserialize<JsonElement>(File.ReadAllText(PathOf(network))).EnumerateObject()
            .Single(property => property.Name != "$schema").Value.EnumerateObject()
            .Single(property => property.Name == $"{network}").Value;

    [TestMethod]
    public void EveryNetwork_HasAnExample_WithEverySetting()
    {
        Assert.AreSequenceEqual(Networks.Select(PathOf).Order(), Directory.GetFiles("config").Order());
        foreach (var network in Networks)
        {
            Assert.AreSequenceEqual(SettingTypes.For(network).Select(type => type.Name).Order(), SettingsIn(network).EnumerateObject().Select(setting => setting.Name).Order(), $"{network}");
        }
    }

    /// <summary>So that nobody mistakes an example for a real account. Only a server can have a default.</summary>
    [TestMethod]
    public void Credentials_ArePlaceholders()
    {
        foreach (var setting in Networks.SelectMany(network => SettingsIn(network).EnumerateObject().Where(setting => SettingTypes.Find(network, setting.Name)!.IsCredential)))
        {
            var value = setting.Value.GetString()!;
            Assert.IsTrue((value.StartsWith('<') && value.EndsWith('>')) || (setting.Name == "Server" && value == "bsky.social"), $"{setting.Name}: {value}");
        }
    }

    /// <summary>These don't change how threads look, so <see cref="Defaults_ChangeNothing"/> can't check them.</summary>
    [TestMethod]
    [DataRow("Silent", "false")]
    [DataRow("IfImageRefused", "stop")]
    public void PostingSettings_HaveTheirDefaults(string name, string expected)
    {
        foreach (var network in Networks.Where(network => SettingTypes.Find(network, name) != null))
        {
            Assert.AreEqual(expected, SettingsIn(network).GetProperty(name).ToString().ToLowerInvariant(), $"{network}");
        }
    }

    /// <summary>The thread is long enough to need several posts, with tags and numbers, on every network.</summary>
    [TestMethod]
    public void Defaults_ChangeNothing()
    {
        foreach (var network in Networks)
        {
            var settings = new AccountSettings(new Dictionary<string, string>(), jsonPaths: [PathOf(network)]);
            var response = new ThreadBuilder(network)
                .WithMessage(new SocialSnippet(string.Join(' ', Enumerable.Repeat("twelve chars", 700))))
                .WithTag(new SocialSnippet("Presence", SnippetType.Tag))
                .WithSettings(settings)
                .Build();

            Assert.IsGreaterThan(1, response.Threads[network].Posts.Count());
            Assert.AreEqual(Compose(response.Threads[network]), Compose(response.ThreadFor(settings.Accounts.Single(), network)!), $"{network}");
        }

        static string Compose(ComposedThread thread) => string.Join("\n---\n", thread.Posts.Select(post => post.ComposeText()));
    }
}
