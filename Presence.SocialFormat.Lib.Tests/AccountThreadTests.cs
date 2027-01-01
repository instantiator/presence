using Presence.SocialFormat.Lib.Config;
using Presence.SocialFormat.Lib.Constants;
using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.IO;
using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Thread.Builder;

namespace Presence.SocialFormat.Lib.Tests;

/// <summary>Threads for accounts whose settings change them.</summary>
[TestClass]
[TestCategory("Unit")]
public class AccountThreadTests
{
    private static ThreadBuilder CreateBuilder(params SocialNetwork[] networks)
        => new ThreadBuilder(networks.Select(ComposerFactory.ForNetwork))
            .WithMessage(new SocialSnippet(string.Join(' ', Enumerable.Repeat("twelve chars", 92))));

    private static AccountSettings Read(string json) => new(new Dictionary<string, string>(), jsonTexts: [json]);

    private static int Count(ThreadCompositionResponse response, string account) => response.ThreadFor(account, SocialNetwork.Mastodon)!.Posts.Count();

    /// <summary>About 1,200 characters of text.</summary>
    [TestMethod]
    public void AccountsOnOneNetwork_CanHavePostsOfDifferentLengths()
    {
        var settings = Read("""
            { "NEWS": { "Mastodon": { "MaxLength": 5000 } }, "SHORT": { "Mastodon": { "MaxLength": "200" } }, "CLUB": { "Mastodon": { "Visibility": "followers" } } }
            """);

        var response = CreateBuilder(SocialNetwork.Mastodon).WithSettings(settings).Build();

        Assert.IsTrue(response.FullSuccess);
        Assert.AreEqual("1, 7, 3, 3", $"{Count(response, "news")}, {Count(response, "SHORT")}, {Count(response, "CLUB")}, {Count(response, "OTHER")}");
        Assert.AreSequenceEqual(["Mastodon", "Mastodon (NEWS)", "Mastodon (SHORT)"], response.ListThreads().Select(thread => thread.Name));
        Assert.IsTrue(response.ThreadFor("SHORT", SocialNetwork.Mastodon)!.Posts.All(post => post.Length <= 200));
    }

    [TestMethod]
    [DataRow(OutputFormat.JSON)]
    [DataRow(OutputFormat.HR)]
    [DataRow(OutputFormat.MD)]
    public void WithoutSettings_TheOutputIsTheSame(OutputFormat format)
    {
        var variables = new Dictionary<string, string> { ["PATH"] = "/bin", [AccountSettings.AccountsName] = "NEWS", ["NEWS_AT_AppPassword"] = "x", ["NEWS_AT_Unknown"] = "x" };
        var builder = CreateBuilder(SocialNetwork.AT);
        var expected = ThreadCompositionResponseOutputWriter.Encode(format, builder.Build());

        var actual = ThreadCompositionResponseOutputWriter.Encode(format, builder.WithSettings(new AccountSettings(variables)).Build());

        Assert.AreEqual(expected, actual);
        Assert.DoesNotContain("settings", actual);
        Assert.DoesNotContain("accountThreads", actual);
    }

    /// <summary>Gives every credential to every network, along with every other setting.</summary>
    [TestMethod]
    [DataRow(OutputFormat.JSON)]
    [DataRow(OutputFormat.HR)]
    [DataRow(OutputFormat.MD)]
    public void Credentials_AreNeverWritten(OutputFormat format)
    {
        var networks = Enum.GetValues<SocialNetwork>();
        var variables = networks.SelectMany(network => SettingTypes.For(network).Select(type => (Name: $"NEWS_{network}_{type.Name}", Type: type)))
            .ToDictionary(setting => setting.Name, setting => setting.Type.IsCredential ? "tOpSecret" : (setting.Type.Values.Count > 0 ? setting.Type.Values[0] : "300"));
        variables[AccountSettings.AccountsName] = "NEWS";

        var response = CreateBuilder(networks).WithSettings(new AccountSettings(variables)).Build();

        Assert.DoesNotContain("tOpSecret", ThreadCompositionResponseOutputWriter.Encode(format, response));
        Assert.HasCount(SettingTypes.All.Where(type => !type.IsCredential).Sum(type => type.Networks.Length), response.Settings!);
    }

    [TestMethod]
    public void Settings_AreOnlyForTheNetworksThatWereFormatted()
    {
        var settings = Read("""{ "NEWS": { "Mastodon": { "Visibility": "public" }, "DiscordWebhook": { "Silent": true } } }""");

        var response = CreateBuilder(SocialNetwork.Mastodon).WithSettings(settings).Build();

        Assert.AreEqual("NEWS_Mastodon_Visibility", response.Settings!.Single().Key);
        Assert.IsNull(response.AccountThreads);
    }

    [TestMethod]
    public void AccountThreadThatCannotBeComposed_IsAFailure()
    {
        var settings = Read("""{ "NEWS": { "Mastodon": { "MaxLength": 5 } } }""");

        var response = CreateBuilder(SocialNetwork.Mastodon).WithSettings(settings).Build();

        Assert.IsFalse(response.FullSuccess);
        Assert.AreEqual("Mastodon (NEWS)", response.ListThreads().Single(thread => !thread.Thread.Success).Name);
        Assert.Contains("Network: Mastodon (NEWS) ❌", ThreadCompositionResponseOutputWriter.Encode(OutputFormat.HR, response));
    }
}
