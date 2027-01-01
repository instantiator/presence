using System.Globalization;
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

    private static List<string> Texts(ThreadCompositionResponse response, string account, SocialNetwork network)
        => response.ThreadFor(account, network)!.Posts.Select(post => post.ComposeText()).ToList();

    /// <summary>NEWS has no numbers on each network, and CLUB and OTHER have them in the network's usual place.</summary>
    [TestMethod]
    [DataRow(SocialNetwork.AT, "^{0}\\. (twelve|chars) ")]
    [DataRow(SocialNetwork.Mastodon, "^{0}\\. (twelve|chars) ")]
    [DataRow(SocialNetwork.Console, "^{0}\\. (twelve|chars) ")]
    [DataRow(SocialNetwork.DiscordWebhook, " (twelve|chars) /{0}$")]
    [DataRow(SocialNetwork.Slack, " (twelve|chars) /{0}$")]
    [DataRow(SocialNetwork.SlackWebhook, " (twelve|chars) /{0}$")]
    public void AccountsOnOneNetwork_CanHavePostsWithNumbers_OrWithout(SocialNetwork network, string numbered)
    {
        var settings = Read($$$"""{ "NEWS": { "{{{network}}}": { "PostNumbers": "False" } }, "CLUB": { "{{{network}}}": { "PostNumbers": true } } }""");

        var response = CreateBuilder(network).WithMessage(new SocialSnippet(string.Join(' ', Enumerable.Repeat("twelve chars", 700)))).WithSettings(settings).Build();

        Assert.IsTrue(response.FullSuccess);
        var (without, with) = (Texts(response, "NEWS", network), Texts(response, "CLUB", network));
        Assert.IsGreaterThan(1, without.Count);
        foreach (var text in without) { Assert.MatchesRegex("^(twelve|chars)( twelve| chars)*$", text); }
        for (var i = 0; i < with.Count; i++) { Assert.MatchesRegex(string.Format(CultureInfo.InvariantCulture, numbered, i + 1), with[i]); }
        Assert.AreSequenceEqual(Texts(response, "OTHER", network), with);
    }

    [TestMethod]
    [DataRow("true")]
    [DataRow("false")]
    public void SinglePost_IsNeverNumbered(string postNumbers)
    {
        var settings = Read($$"""{ "NEWS": { "Mastodon": { "PostNumbers": {{postNumbers}} } } }""");

        var response = new ThreadBuilder(SocialNetwork.Mastodon).WithMessage(new SocialSnippet("Hello")).WithSettings(settings).Build();

        Assert.AreSequenceEqual(["Hello"], Texts(response, "NEWS", SocialNetwork.Mastodon));
    }

    [TestMethod]
    public void BlankPostNumbers_CountsAsNotGiven()
        => Assert.IsNull(CreateBuilder(SocialNetwork.Mastodon).WithSettings(Read("""{ "NEWS": { "Mastodon": { "PostNumbers": " " } } }""")).Build().AccountThreads);

    /// <summary>A word that fills two posts exactly needs a third if they're numbered.</summary>
    [TestMethod]
    public void WithoutPostNumbers_TextUsesTheWholePost()
    {
        var settings = Read("""{ "NEWS": { "Mastodon": { "PostNumbers": false, "MaxLength": 200 } }, "CLUB": { "Mastodon": { "MaxLength": 200 } } }""");

        var response = new ThreadBuilder(SocialNetwork.Mastodon).WithMessage(new SocialSnippet(new string('x', 400))).WithSettings(settings).Build();

        Assert.AreSequenceEqual([200, 200], response.ThreadFor("NEWS", SocialNetwork.Mastodon)!.Posts.Select(post => post.Length));
        Assert.AreEqual(3, Count(response, "CLUB"));
    }

    [TestMethod]
    [DataRow(SocialNetwork.Mastodon)]
    [DataRow(SocialNetwork.SlackWebhook)]
    public void PostNumbers_WorksWithMaxLengthAndTagsOnAllPosts(SocialNetwork network)
    {
        var settings = Read($$$"""{ "NEWS": { "{{{network}}}": { "PostNumbers": false, "MaxLength": 200, "TagsOnAllPosts": true } } }""");

        var response = CreateTaggedBuilder(network).WithSettings(settings).Build();

        Assert.IsTrue(response.FullSuccess);
        Assert.IsTrue(response.ThreadFor("NEWS", network)!.Posts.All(post => post.Length <= 200));
        foreach (var text in Texts(response, "NEWS", network)) { Assert.MatchesRegex(@"^(twelve|chars)( twelve| chars)*(\n\n| )#news$", text); }
    }

    [TestMethod]
    public void WithoutPostNumbers_PostsForExtraImagesStillSayTheyContinue()
    {
        var images = Enumerable.Range(1, 9).Select(i => new SocialSnippet($"Image {i}", SnippetType.Image, $"https://example.com/{i}.png"));
        var settings = Read("""{ "NEWS": { "Mastodon": { "PostNumbers": false } } }""");

        var response = new ThreadBuilder(SocialNetwork.Mastodon).WithMessage(new SocialSnippet("Pictures")).WithMessages(images).WithSettings(settings).Build();

        Assert.AreSequenceEqual(["Pictures", "(continued...)", "(continued...)"], Texts(response, "NEWS", SocialNetwork.Mastodon));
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
