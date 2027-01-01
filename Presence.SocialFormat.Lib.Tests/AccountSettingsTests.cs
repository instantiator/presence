using System.Text.Json;
using Presence.SocialFormat.Lib.Config;
using Presence.SocialFormat.Lib.Networks;

namespace Presence.SocialFormat.Lib.Tests;

[TestClass]
[TestCategory("Unit")]
public class AccountSettingsTests
{
    private const string Secret = "tOpSecret";
    private const string Name = "NEWS_Mastodon_MaxLength";

    private static readonly Dictionary<string, string> None = [];

    private static string Json(int length) => $$"""{ "NEWS": { "Mastodon": { "MaxLength": {{length}} } } }""";

    private static Dictionary<string, string> Variable(string value, string name = Name) => new() { [name] = value };

    private static AccountSettings Read(string json) => new(None, jsonTexts: [json]);

    private static string WithJsonFiles(Func<string[], AccountSettings> read, params string[] contents)
    {
        var paths = contents.Select(_ => Path.GetTempFileName()).ToArray();
        try
        {
            foreach (var (path, json) in paths.Zip(contents)) { File.WriteAllText(path, json); }
            return read(paths).ForThread("NEWS", SocialNetwork.Mastodon)["MaxLength"];
        }
        finally
        {
            foreach (var path in paths) { File.Delete(path); }
        }
    }

    /// <summary>Gives every source a value of its own, apart from the strongest, and checks who wins. Each is numbered by its strength.</summary>
    [TestMethod]
    [DataRow(1)]
    [DataRow(2)]
    [DataRow(3)]
    [DataRow(4)]
    [DataRow(5)]
    [DataRow(6)]
    [DataRow(7)]
    [DataRow(8)]
    [DataRow(9)]
    public void EachSource_OverridesThoseBeforeIt(int strongest)
    {
        // an empty object stands for a source that doesn't mention the setting
        string JsonUpTo(int strength) => strength <= strongest ? Json(strength) : "{}";
        T[] Given<T>(int strength, T source) => strength <= strongest ? [source] : [];

        var length = WithJsonFiles(paths =>
        {
            var variables = new Dictionary<string, string> { [AccountSettings.JsonName] = Json(1) };
            // capital letters make no difference
            if (strongest >= 7) { variables["NEWS_MASTODON_MAXLENGTH"] = "7"; }
            return new AccountSettings(
                variables,
                strongest >= 6 ? Variable("6") : None,
                paths,
                [JsonUpTo(4), JsonUpTo(5)],
                [.. Given(8, "$.NEWS.Mastodon.MaxLength: 8"), .. Given(9, "$.news.mastodon.maxlength: 9")]);
        }, JsonUpTo(2), JsonUpTo(3));

        Assert.AreEqual($"{strongest}", length);
    }

    [TestMethod]
    public void JsonVariable_InAnEnvFile_IsStillTheWeakest()
    {
        var file = new Dictionary<string, string> { [AccountSettings.JsonName] = Json(1) };

        Assert.AreEqual("2", new AccountSettings(None, file, jsonTexts: [Json(2)]).All[Name]);
        Assert.AreEqual("3", new AccountSettings(Variable(Json(3), AccountSettings.JsonName), file).All[Name]);
    }

    [TestMethod]
    public void Sources_AreCombined_OneSettingAtATime()
    {
        var settings = new AccountSettings(Variable("public", "NEWS_Mastodon_Visibility"), jsonTexts: [Json(300), """{ "NEWS": { "Mastodon": { "Server": "a.example" } } }"""]);

        Assert.AreEqual("a.example", settings.All["NEWS_Mastodon_Server"]);
        Assert.AreSequenceEqual(["MaxLength=300", "Visibility=public"], settings.ForThread("NEWS", SocialNetwork.Mastodon).Select(s => $"{s.Key}={s.Value}"));
    }

    [TestMethod]
    [DataRow("""{ "NEWS": { "Mastodon": { "MaxLength": 300 } } }""", Name, "300")]
    [DataRow("""{ "NEWS": { "Mastodon": { "MaxLength": "300" } } }""", Name, "300")]
    [DataRow("""{ "NEWS_Mastodon_MaxLength": 300 }""", Name, "300")]
    [DataRow("""{ "NEWS": { "DiscordWebhook": { "Silent": true } } }""", "NEWS_DiscordWebhook_Silent", "true")]
    [DataRow("""{ "MY_AT_NEWS": { "Mastodon": { "Server": null } } }""", "MY_AT_NEWS_Mastodon_Server", null)]
    public void Json_CanHaveEitherShape_WithOrWithoutQuotes(string json, string name, string? expected)
    {
        var settings = Read(json);

        Assert.AreEqual(expected, settings.All[name]);
        Assert.AreEqual(name[..name.IndexOf(expected == null ? "_Mastodon" : "_", StringComparison.Ordinal)], settings.Accounts.Single());
    }

    /// <summary>A setting from each place that it can be given, apart from a formatted thread.</summary>
    private static Func<AccountSettings>[] FromEachSource(string setting, string value) =>
    [
        () => Read($$"""{ "NEWS": { "DiscordWebhook": { "{{setting}}": "{{value}}" } } }"""),
        () => new(None, Variable(value, $"NEWS_DiscordWebhook_{setting}")),
        () => new(Variable(value, $"NEWS_DiscordWebhook_{setting}")),
        () => new(None, jsonParameters: [$"$.NEWS.DiscordWebhook.{setting}: {value}"])
    ];

    [TestMethod]
    [DataRow("true")]
    [DataRow("True")]
    [DataRow("FALSE")]
    public void TrueOrFalse_CanBeInAnyCase(string value)
    {
        foreach (var setting in new[] { "Silent", "Forum" })
        {
            foreach (var read in FromEachSource(setting, value))
            {
                Assert.AreEqual(value, read().ForThread("NEWS", SocialNetwork.DiscordWebhook)[setting]);
            }
        }
    }

    [TestMethod]
    [DataRow("yes")]
    [DataRow("1")]
    [DataRow("ture")]
    public void AnythingButTrueOrFalse_IsRefused(string value)
    {
        foreach (var setting in new[] { "Silent", "Forum" })
        {
            foreach (var read in FromEachSource(setting, value))
            {
                var error = Assert.ThrowsExactly<ArgumentException>(() => read().ForThread("NEWS", SocialNetwork.DiscordWebhook));

                Assert.Contains($"{setting} isn't valid. Use one of: true, false", error.Message);
            }
        }
    }

    /// <summary>A blank single value has its own error, so it's left out here.</summary>
    [TestMethod]
    public void BlankTrueOrFalse_CountsAsNotGiven()
    {
        foreach (var setting in new[] { "Silent", "Forum" })
        {
            foreach (var read in FromEachSource(setting, "")[..^1])
            {
                Assert.IsEmpty(read().ForThread("NEWS", SocialNetwork.DiscordWebhook));
            }
        }
    }

    /// <summary>Files can name their schema. People also pass objects that hold unrelated secrets.</summary>
    [TestMethod]
    public void OtherNames_AreIgnored()
        => Assert.AreEqual("NEWS", Read("""{ "$schema": "https://example.com", "NUGET_KEY": "x", "NEWS": { "AT": { "MaxLength": 10 } } }""").Accounts.Single());

    [TestMethod]
    [DataRow(null, "B,A", "")]
    [DataRow(" ", "B,A", "")]
    [DataRow("a, C", "a,C", "B")]
    public void Accounts_AreThoseInTheJson_UnlessTheyAreListed(string? listed, string expected, string unused)
    {
        const string json = """{ "B": { "AT": { "MaxLength": 10 } }, "A": { "AT": { "MaxLength": 10 } } }""";
        var variables = new Dictionary<string, string?> { [AccountSettings.AccountsName] = listed };

        var settings = new AccountSettings(variables, jsonTexts: [json]);

        Assert.AreEqual(expected, string.Join(',', settings.Accounts));
        Assert.AreEqual(unused, string.Join(',', settings.UnusedAccounts));
    }

    [TestMethod]
    [DataRow("""{ "NEWS": { "Mastodon": { "Visiblity": "SECRET" } } }""", "Setting not recognised: NEWS.Mastodon.Visiblity. Mastodon accounts accept: AccessToken, IfImageRefused, MaxLength, PostNumbers, Server, TagsOnAllPosts, Visibility")]
    [DataRow("""{ "NEWS": { "Mastodon": { "Visibility": "SECRET" } } }""", "NEWS.Mastodon.Visibility isn't valid. Use one of: public, quiet-public, followers")]
    [DataRow("""{ "NEWS": { "AT": { "MaxLength": 301 } } }""", "NEWS.AT.MaxLength isn't valid. Use a whole number, up to 300")]
    [DataRow("""{ "NEWS": { "AT": { "MaxLength": 0 } } }""", "NEWS.AT.MaxLength isn't valid. Use a whole number, up to 300")]
    [DataRow("""{ "NEWS": { "Mastodon": { "MaxLength": "SECRET" } } }""", "NEWS.Mastodon.MaxLength isn't valid. Use a whole number, eg. 500")]
    [DataRow("""{ "NEWS": { "AT": { "Forum": "true" } } }""", "Setting not recognised: NEWS.AT.Forum. AT accounts accept: AccountName, AppPassword, IfImageRefused, MaxLength, PostNumbers, Server, TagsOnAllPosts")]
    [DataRow("""{ "NEWS": { "AT": { "TagsOnAllPosts": "SECRET" } } }""", "NEWS.AT.TagsOnAllPosts isn't valid. Use one of: true, false")]
    [DataRow("""{ "NEWS": { "AT": { "TagsOnAllPosts": 1 } } }""", "NEWS.AT.TagsOnAllPosts isn't valid. Use one of: true, false")]
    [DataRow("""{ "NEWS": { "AT": { "PostNumbers": "SECRET" } } }""", "NEWS.AT.PostNumbers isn't valid. Use one of: true, false")]
    [DataRow("""{ "NEWS": { "Mastdon": { "Server": "SECRET" } } }""", "Network not recognised: NEWS.Mastdon. Use one of: Console, AT, SlackWebhook, Mastodon, DiscordWebhook, Slack")]
    [DataRow("""{ "NEWS": { "3": { "Server": "SECRET" } } }""", "Network not recognised: NEWS.3. Use one of: Console, AT, SlackWebhook, Mastodon, DiscordWebhook, Slack")]
    [DataRow("""{ "NEWS": { "Mastodon": "SECRET" } }""", """NEWS.Mastodon should hold settings, eg. { "MaxLength": 300 }""")]
    [DataRow("""{ "NEWS": { "Mastodon": { "Server": ["SECRET"] } } }""", "NEWS.Mastodon.Server should be text, a number, true or false.")]
    [DataRow("""{ "NEWS": { "Mastodon": { "Server": { "a": "SECRET" } } } }""", "NEWS.Mastodon.Server should be text, a number, true or false.")]
    [DataRow("""{ "NEWS": { "Mastodon": { "Server": "SECRET", "server": "SECRET" } } }""", "--json-config gives a setting more than once: NEWS.Mastodon.server. Remove all but one.")]
    [DataRow("""{ "NEWS": { "Mastodon": { "Server": "SECRET" } }, "NEWS_Mastodon_Server": "SECRET" }""", "--json-config gives a setting more than once: NEWS_Mastodon_Server. Remove all but one.")]
    public void MistakeInJson_IsExplained_WithoutItsValue(string json, string expected)
    {
        var error = Assert.ThrowsExactly<ArgumentException>(() => Read(json));

        Assert.AreEqual(expected, error.Message);
    }

    [TestMethod]
    [DataRow("{ SECRET }", "--json-config isn't valid JSON. Check line 1, near character 3.")]
    [DataRow("\"SECRET\"", """--json-config isn't a JSON object, eg. { "NEWS": { "Mastodon": { "MaxLength": 500 } } }""")]
    public void InvalidJson_IsExplained_WithoutItsContent(string json, string expected)
        => Assert.AreEqual(expected, Assert.ThrowsExactly<JsonException>(() => Read(json)).Message);

    [TestMethod]
    public void MissingFile_IsNamed()
        => Assert.AreEqual("Configuration file not found: missing.json", Assert.ThrowsExactly<FileNotFoundException>(() => new AccountSettings(None, jsonPaths: ["missing.json"])).Message);

    [TestMethod]
    public void JsonInsteadOfAPath_IsNotShown()
        => Assert.DoesNotContain(Secret, Assert.ThrowsExactly<ArgumentException>(() => new AccountSettings(None, jsonPaths: ["{\"NEWS\":{\"Mastodon\":{\"AccessToken\":\"" + Secret + "\"}}}"])).Message);

    [TestMethod]
    [DataRow("$.NEWS.Mastodon.Server: https://a.example:8080", "NEWS_Mastodon_Server", "https://a.example:8080")]
    [DataRow("NEWS.Mastodon.MaxLength:5", Name, "5")]
    [DataRow("NEWS_Mastodon_MaxLength: 5", Name, "5")]
    [DataRow("MY_Slack_NEWS.Mastodon.MaxLength: 5", "MY_Slack_NEWS_Mastodon_MaxLength", "5")]
    [DataRow("PRESENCE_ACCOUNTS: NEWS", "PRESENCE_ACCOUNTS", "NEWS")]
    public void Parameter_IsAPathAndAValue(string parameter, string name, string expected)
        => Assert.AreEqual(expected, new AccountSettings(None, jsonParameters: [parameter]).All[name]);

    [TestMethod]
    [DataRow(Secret)]
    [DataRow("$.NEWS.Mastodon.MaxLength")]
    [DataRow("$.NEWS.Mastodon: " + Secret)]
    [DataRow("$.NEWS..MaxLength: " + Secret)]
    [DataRow("MaxLength: " + Secret)]
    public void ParameterInAnotherForm_IsExplained(string parameter)
        => Assert.AreEqual("--json-parameter needs a path and a value, eg. '$.NEWS.Mastodon.MaxLength: 500'",
            Assert.ThrowsExactly<ArgumentException>(() => new AccountSettings(None, jsonParameters: [parameter])).Message);

    /// <summary>Gives a length as JSON, which is the weakest source, and then a blank in each place that could override it.</summary>
    [TestMethod]
    [DataRow("")]
    [DataRow("  ")]
    public void Blank_IsIgnored_WhereverItIs(string blank)
    {
        var json = $$"""{ "NEWS": { "Mastodon": { "MaxLength": "{{blank}}" } } }""";
        var given = new Dictionary<string, string> { [AccountSettings.JsonName] = Json(300) };
        var fromThread = new AccountSettings(given);
        fromThread.AddFromThread(Variable(blank));

        Assert.AreEqual("300", WithJsonFiles(paths => new(given, jsonPaths: paths), json), "file");
        Assert.AreEqual("300", new AccountSettings(given, jsonTexts: [json]).All[Name], "--json-config");
        Assert.AreEqual("300", new AccountSettings(given, Variable(blank)).All[Name], ".env file");
        Assert.AreEqual("300", new AccountSettings(Variable(blank, "NEWS_MASTODON_MAXLENGTH"), given).All[Name], "variable");
        Assert.AreEqual("300", new AccountSettings(given, jsonParameters: [$"$.NEWS.Mastodon.MaxLength:{blank}"]).All[Name], "--json-parameter");
        Assert.AreEqual("300", fromThread.All[Name], "thread");
        Assert.AreEqual("300", new AccountSettings(Variable(blank, AccountSettings.JsonName), given).All[Name], AccountSettings.JsonName);
    }

    /// <summary>eg. a GitHub secret that isn't set. The name is kept if nothing else gives it, so that an error can say what's missing.</summary>
    [TestMethod]
    public void BlankCredentialOrAccounts_IsIgnored()
    {
        const string json = """{ "PRESENCE_ACCOUNTS": "NEWS", "NEWS": { "Mastodon": { "AccessToken": "token" } }, "CLUB": { "Mastodon": { "AccessToken": "token" } } }""";
        var blanks = new Dictionary<string, string> { [AccountSettings.AccountsName] = "", ["NEWS_Mastodon_AccessToken"] = "", ["NEWS_Mastodon_Server"] = "" };

        var settings = new AccountSettings(blanks, jsonTexts: [json], jsonParameters: ["PRESENCE_ACCOUNTS:", "$.NEWS.Mastodon.AccessToken:"]);

        Assert.AreEqual("NEWS", settings.Accounts.Single());
        Assert.AreEqual("token", settings.All["NEWS_Mastodon_AccessToken"]);
        Assert.AreEqual("", settings.All["NEWS_Mastodon_Server"]);
    }

    /// <summary>Each is the last of several files, or a later kind of source.</summary>
    [TestMethod]
    public void NullInJson_ClearsWhatCameBefore_ButNotAfter()
    {
        const string cleared = """{ "news": { "mastodon": { "maxLength": null } } }""";
        var earlier = new Dictionary<string, string> { [AccountSettings.JsonName] = Json(300) };

        string? Length(AccountSettings settings) => settings.ForThread("NEWS", SocialNetwork.Mastodon).GetValueOrDefault("MaxLength");

        Assert.IsNull(Length(new(earlier, jsonTexts: [cleared])));
        Assert.IsNull(Length(new(None, jsonTexts: [Json(300), cleared])));
        Assert.IsNull(Length(new(Variable(" "), jsonTexts: [Json(300), cleared])), "A blank shouldn't bring it back");
        Assert.AreEqual("200", Length(new(None, jsonTexts: [Json(300), cleared, Json(200)])));
        Assert.AreEqual("200", Length(new(Variable("200"), jsonTexts: [Json(300), cleared])));
        Assert.AreEqual("200", WithJsonFiles(paths => new(None, jsonPaths: paths), Json(300), cleared, Json(200)));
        Assert.ThrowsExactly<KeyNotFoundException>(() => WithJsonFiles(paths => new(None, jsonPaths: paths), Json(300), cleared));
    }

    [TestMethod]
    public void NullParameter_ClearsEverySource_EvenTheThread()
    {
        const string name = "NEWS_Mastodon_Visibility";
        const string cleared = "$.NEWS.Mastodon.Visibility: null";

        Dictionary<string, string> Settings(params string[] parameters)
        {
            var settings = new AccountSettings(Variable("public", name), Variable("public", name), jsonTexts: ["""{ "NEWS": { "Mastodon": { "Visibility": "public" } } }"""], jsonParameters: parameters);
            settings.AddFromThread(Variable("followers", name));
            return settings.ForThread("NEWS", SocialNetwork.Mastodon);
        }

        Assert.AreEqual("followers", Settings()["Visibility"]);
        Assert.IsEmpty(Settings(cleared));
        Assert.IsEmpty(Settings(cleared, "$.NEWS.Mastodon.Visibility: "));
        Assert.AreEqual("quiet-public", Settings(cleared, "$.NEWS.Mastodon.Visibility: quiet-public")["Visibility"]);
    }

    [TestMethod]
    [DataRow("PRESENCE_ACCOUNTS: null")]
    [DataRow("presence_accounts: null")]
    public void NullAccounts_MeansEveryAccountInTheJson(string parameter)
    {
        var listed = Variable("NEWS", AccountSettings.AccountsName);

        Assert.AreSequenceEqual(["NEWS", "CLUB"], new AccountSettings(listed, jsonTexts: ["""{ "NEWS": { "AT": { "MaxLength": 1 } }, "CLUB": { "AT": { "MaxLength": 1 } } }"""], jsonParameters: [parameter]).Accounts);
        Assert.IsNull(new AccountSettings(listed, jsonParameters: [parameter]).All[AccountSettings.AccountsName]);
    }

    /// <summary>Variables often end with a line break, eg. when they come from a file or a workflow.</summary>
    [TestMethod]
    [DataRow("300\n", Name, "MaxLength", "300")]
    [DataRow(" public ", "NEWS_Mastodon_Visibility", "Visibility", "public")]
    public void SpaceAroundAValue_IsIgnored(string value, string name, string setting, string expected)
        => Assert.AreEqual(expected, new AccountSettings(Variable(value, name)).ForThread("NEWS", SocialNetwork.Mastodon)[setting]);

    [TestMethod]
    public void WrongValueInAVariable_IsExplained_WithoutIt()
        => Assert.AreEqual("NEWS_Mastodon_MaxLength isn't valid. Use a whole number, eg. 500",
            Assert.ThrowsExactly<ArgumentException>(() => new AccountSettings(Variable(Secret)).ForThread("NEWS", SocialNetwork.Mastodon)).Message);

    /// <summary>Otherwise, a thread from somebody else could have the account's token sent to their server.</summary>
    [TestMethod]
    [DataRow("NEWS_Mastodon_Server")]
    [DataRow("NEWS_Mastodon_AccessToken")]
    [DataRow("NEWS_Mastodon_Unknown")]
    [DataRow("PRESENCE_ACCOUNTS")]
    public void Thread_CannotSetAnythingElse(string name)
    {
        var settings = Read(Json(300));

        var error = Assert.ThrowsExactly<ArgumentException>(() => settings.AddFromThread(Variable(Secret, name)));

        Assert.AreEqual($"The formatted thread has a setting that it can't: {name}. Format it again.", error.Message);
    }

    /// <summary>So the posting tool can say that it had a different value, as it's too late to use either.</summary>
    [TestMethod]
    public void ThreadSettings_ForFormatting_DoNotReplaceWhatWasGiven()
    {
        var settings = Read(Json(300));

        settings.AddFromThread(new Dictionary<string, string> { [Name] = "60", ["NEWS_Mastodon_Visibility"] = "followers" });

        Assert.AreEqual("300", settings.All[Name]);
        Assert.AreEqual("followers", settings.All["NEWS_Mastodon_Visibility"]);
    }

    [TestMethod]
    public void ThreadSettings_ForANetworkThatIsNotUsed_AreIgnored()
    {
        var settings = Read(Json(300));

        settings.AddFromThread(Variable("true", "NEWS_DiscordWebhook_Silent"));

        Assert.IsFalse(settings.All.ContainsKey("NEWS_DiscordWebhook_Silent"));
    }
}
