namespace Presence.Console.Tests;

/// <summary>Checks <c>validate</c>, which finds mistakes without doing anything else.</summary>
[TestClass]
[TestCategory("Unit")]
public class ValidateTests
{
    private const string Secret = "tOpSecret";

    private static readonly Dictionary<string, string> None = [];

    private static async Task<string> Thread(string networks) => (await Tool.FormatAsync("Hello world", "-i", "MD", "-n", networks)).Output;

    private static string[] Lines(string text) => text.Split('\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

    /// <summary>NB. These could never connect, so the network can't have been used.</summary>
    [TestMethod]
    public async Task PostingTool_ChecksEveryAccount_WithoutConnecting()
    {
        const string accounts = $$"""{ "NEWS": { "Mastodon": { "Server": "nowhere.invalid", "AccessToken": "{{Secret}}" } }, "TEST": { "Console": { "PrintPrefix": "{{Secret}}>" } } }""";

        var result = await Tool.PostAsync(await Thread("Mastodon,Console"), None, "validate", "-j", accounts);

        Assert.AreEqual(0, result.ExitCode, result.Errors);
        Assert.AreSequenceEqual(["Valid: NEWS Mastodon", "Valid: TEST Console", "Valid: the thread"], Lines(result.Output));
        Assert.AreEqual(string.Empty, result.Errors, "Nothing should be posted, not even to the console");
    }

    [TestMethod]
    public async Task PostingTool_ListsEverythingMissing()
    {
        const string accounts = """{ "NEWS": { "Mastodon": { "Visibility": "public" }, "AT": { "AccountName": "someone", "AppPassword": "" } }, "CLUB": { "DiscordWebhook": { "Silent": true } } }""";

        var result = await Tool.PostAsync(string.Empty, new() { ["PRESENCE_ACCOUNTS"] = "NEWS,CLUB,NOBODY" }, "VALIDATE", "-j", accounts);

        Assert.AreEqual(1, result.ExitCode);
        foreach (var missing in new[] { "NEWS_AT_AppPassword", "NEWS_Mastodon_Server", "NEWS_Mastodon_AccessToken", "CLUB_DiscordWebhook_IncomingWebhookUrl" })
        {
            Assert.Contains($"Error: Missing credential: {missing}", Lines(result.Errors));
        }
        Assert.Contains("Error: No credentials found for account: NOBODY", result.Errors);
    }

    /// <summary>Only a whole value in &lt; and &gt; is a placeholder, and only if it's used once everything is combined.</summary>
    [TestMethod]
    public async Task PostingTool_RefusesPlaceholders_AlongWithAnythingMissing()
    {
        const string accounts = """
            {
              "NEWS": { "Mastodon": { "Server": "<your server>", "AccessToken": " <your access token> " }, "AT": { "AccountName": "<your account>" } },
              "CLUB": { "Console": { "PrintPrefix": "<club> says" } },
              "UNUSED": { "Console": { "PrintPrefix": "<prefix>" } }
            }
            """;
        var variables = new Dictionary<string, string> { ["PRESENCE_ACCOUNTS"] = "NEWS,CLUB", ["NEWS_AT_AccountName"] = "someone" };

        var result = await Tool.PostAsync(string.Empty, variables, "validate", "-j", accounts);
        var onlyPlaceholders = await Tool.PostAsync(string.Empty, new(variables) { ["NEWS_AT_AppPassword"] = Secret }, "validate", "-j", accounts);

        string[] placeholders =
        [
            "Error: NEWS_Mastodon_Server is still a placeholder. Replace all of it, including the < and >.",
            "Error: NEWS_Mastodon_AccessToken is still a placeholder. Replace all of it, including the < and >."
        ];
        Assert.AreEqual(1, result.ExitCode);
        Assert.AreSequenceEqual([.. placeholders, "Error: Missing credential: NEWS_AT_AppPassword"], Lines(result.Errors).Where(line => line.StartsWith("Error", StringComparison.Ordinal)));
        Assert.AreEqual(1, onlyPlaceholders.ExitCode);
        Assert.AreSequenceEqual(placeholders, Lines(onlyPlaceholders.Errors).Where(line => line.StartsWith("Error", StringComparison.Ordinal)));
        Assert.DoesNotContain("Valid", onlyPlaceholders.Output);
    }

    [TestMethod]
    public async Task PostingTool_NeedsAThreadForEachNetwork_IfItHasOne()
    {
        const string accounts = """{ "NEWS": { "SlackWebhook": { "IncomingWebhookUrl": "https://hooks.slack.com/services/a" }, "Console": { "PrintPrefix": ">", "MaxLength": 90 } } }""";

        var withThread = await Tool.PostAsync(await Thread("Console"), None, "validate", "-j", accounts);
        var without = await Tool.PostAsync(string.Empty, None, "validate", "-j", accounts);

        Assert.AreEqual(1, withThread.ExitCode);
        Assert.Contains("Error: NEWS SlackWebhook: No thread was formatted for SlackWebhook.", withThread.Errors);
        Assert.Contains("Warning: NEWS Console: MaxLength only affects formatting", withThread.Errors);
        Assert.AreEqual(0, without.ExitCode, without.Errors);
        Assert.Contains("No thread was given, so only the configuration was checked.", without.Output);
    }

    [TestMethod]
    public async Task FormattingTool_ChecksSettingsAndInput_ButNotCredentials()
    {
        var result = await Tool.FormatAsync("Hello world", "validate", "-i", "MD", "-j", """{ "NEWS": { "Mastodon": { "MaxLength": 300 } } }""");

        Assert.AreEqual(0, result.ExitCode, result.Errors);
        Assert.Contains("Valid: settings for NEWS", result.Output);
        Assert.Contains("validate with the posting tool", result.Output);
        Assert.Contains("Valid: the thread", result.Output);
        Assert.DoesNotContain("Hello world", result.Output);
    }

    /// <summary>The same check runs before the tools do anything else, so they list every mistake too.</summary>
    [TestMethod]
    [DataRow("validate")]
    [DataRow("-n", "Mastodon")]
    public async Task EveryMistakeInTheJson_IsListed_WithoutItsValue(params string[] arguments)
    {
        const string mistakes = $$"""{ "NEWS": { "Mastodon": { "Visiblity": "{{Secret}}", "MaxLength": "{{Secret}}", "Visibility": ["{{Secret}}"] }, "Mastdon": { "Server": "{{Secret}}", "AccessToken": "{{Secret}}" } } }""";

        var result = await Tool.FormatAsync(string.Empty, [.. arguments, "-i", "MD", "-j", mistakes]);

        Assert.AreEqual(1, result.ExitCode);
        var errors = Lines(result.Errors);
        Assert.HasCount(4, errors);
        Assert.StartsWith("Error: Setting not recognised: NEWS.Mastodon.Visiblity.", errors[0]);
        Assert.StartsWith("Error: NEWS.Mastodon.MaxLength isn't valid.", errors[1]);
        Assert.AreEqual("Error: NEWS.Mastodon.Visibility should be text, a number, true or false.", errors[2]);
        Assert.StartsWith("Error: Network not recognised: NEWS.Mastdon.", errors[3]);
        Assert.DoesNotContain(Secret, result.Errors);
    }

    [TestMethod]
    public async Task FormattingTool_ChecksVariables_AndNeedsSomethingToCheck()
    {
        var variables = new Dictionary<string, string>
        {
            ["PRESENCE_ACCOUNTS"] = "TEST,TEST2",
            ["TEST_Mastodon_MaxLength"] = Secret,
            ["test2_at_MaxLenght"] = Secret,
            ["TEST3_AT_MaxLength"] = Secret
        };

        var invalid = await Tool.FormatWithAsync(string.Empty, variables, "validate");
        var nothing = await Tool.FormatAsync(string.Empty, "validate");

        Assert.AreEqual(1, invalid.ExitCode);
        var errors = Lines(invalid.Errors);
        Assert.HasCount(2, errors, "TEST3 isn't listed, so it isn't used");
        Assert.Contains("Error: TEST_Mastodon_MaxLength isn't valid. Use a whole number, eg. 500", errors);
        Assert.Contains("Error: Setting not recognised: test2_at_MaxLenght. AT accounts accept:", invalid.Errors);
        Assert.DoesNotContain(Secret, invalid.Errors);
        Assert.AreEqual(1, nothing.ExitCode);
        Assert.Contains("There's nothing to check.", nothing.Errors);
    }

    [TestMethod]
    public async Task Input_ThatIsNotRight_IsExplained()
    {
        var request = await Tool.FormatAsync("""{ "mesage": [] }""", "validate", "-i", "JSON");
        var thread = await Tool.PostAsync("Hello world", None, "validate", "-j", """{ "TEST": { "Console": { "PrintPrefix": ">" } } }""");

        Assert.AreEqual(1, request.ExitCode);
        Assert.Contains("mesage", request.Errors);
        Assert.AreEqual(1, thread.ExitCode);
        Assert.Contains("Standard input isn't the JSON expected.", thread.Errors);
    }

    /// <summary>So that people can find it.</summary>
    [TestMethod]
    public async Task Help_DescribesIt()
    {
        Assert.Contains("Presence.SocialFormat.Console validate", (await Tool.FormatAsync(string.Empty, "--help")).Output);
        Assert.Contains("Presence.Posting.Console validate", (await Tool.PostAsync(string.Empty, None, "validate", "--help")).Output);
    }
}
