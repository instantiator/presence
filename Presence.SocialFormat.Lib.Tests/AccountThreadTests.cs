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

    /// <summary>Which posts have tags, eg. <c>100</c> if only the first of three does.</summary>
    private static string TaggedPosts(ThreadCompositionResponse response, string account, SocialNetwork network)
        => string.Concat(response.ThreadFor(account, network)!.Posts.Select(post => post.Suffix.Any(snippet => snippet.SnippetType == SnippetType.Tag) ? '1' : '0'));

    private static ThreadBuilder CreateTaggedBuilder(SocialNetwork network, string tag = "news")
        => CreateBuilder(network).WithTag(new SocialSnippet(tag, SnippetType.Tag));

    /// <summary>NEWS and CLUB differ on each network, and OTHER has the network's usual thread.</summary>
    [TestMethod]
    [DataRow(SocialNetwork.Mastodon, "100")]
    [DataRow(SocialNetwork.AT, "10000")]
    [DataRow(SocialNetwork.Console, "11111111111111")]
    public void AccountsOnOneNetwork_CanHaveTagsOnEveryPost_OrOnlyTheFirst(SocialNetwork network, string usual)
    {
        var settings = Read($$$"""{ "NEWS": { "{{{network}}}": { "TagsOnAllPosts": true } }, "CLUB": { "{{{network}}}": { "TagsOnAllPosts": "False" } } }""");

        var response = CreateTaggedBuilder(network).WithSettings(settings).Build();

        Assert.IsTrue(response.FullSuccess);
        Assert.MatchesRegex("^11+$", TaggedPosts(response, "NEWS", network));
        Assert.MatchesRegex("^10+$", TaggedPosts(response, "CLUB", network));
        Assert.AreEqual(usual, TaggedPosts(response, "OTHER", network));
    }

    [TestMethod]
    public void BlankTagsOnAllPosts_CountsAsNotGiven()
        => Assert.IsNull(CreateTaggedBuilder(SocialNetwork.Mastodon).WithSettings(Read("""{ "NEWS": { "Mastodon": { "TagsOnAllPosts": " " } } }""")).Build().AccountThreads);

    [TestMethod]
    public void TagsOnAllPosts_WorksWithMaxLength()
    {
        var settings = Read("""{ "NEWS": { "Mastodon": { "TagsOnAllPosts": true, "MaxLength": 200 } }, "SHORT": { "Mastodon": { "MaxLength": 200 } } }""");

        var response = CreateTaggedBuilder(SocialNetwork.Mastodon, new string('a', 60)).WithSettings(settings).Build();

        Assert.IsTrue(response.FullSuccess);
        Assert.DoesNotContain("0", TaggedPosts(response, "NEWS", SocialNetwork.Mastodon));
        Assert.IsTrue(response.ThreadFor("NEWS", SocialNetwork.Mastodon)!.Posts.All(post => post.Length <= 200));
        Assert.IsGreaterThan(Count(response, "SHORT"), Count(response, "NEWS"), "Tags should leave less room for text");
    }

    [TestMethod]
    public void TagsThatLeaveTooLittleRoom_AreExplained()
    {
        var settings = Read("""{ "NEWS": { "Mastodon": { "TagsOnAllPosts": true, "MaxLength": 60 } } }""");

        var response = CreateTaggedBuilder(SocialNetwork.Mastodon, new string('a', 50)).WithSettings(settings).Build();

        Assert.IsFalse(response.FullSuccess);
        Assert.AreEqual("Insufficient space for text in post 1. Use fewer or shorter tags, or a higher MaxLength if the network allows it.",
            response.ThreadFor("NEWS", SocialNetwork.Mastodon)!.ExceptionMessage);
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
