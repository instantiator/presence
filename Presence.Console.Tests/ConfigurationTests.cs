using System.Text.Json;
using Presence.SocialFormat.Lib.Tests;

namespace Presence.Console.Tests;

/// <summary>Gives configuration to both tools, as people would on the command line. Other tests cover each setting and mistake.</summary>
[TestClass]
[TestCategory("Unit")]
public class ConfigurationTests
{
    private const string Secret = "tOpSecret";

    /// <summary>Too long for one post on the console, which usually holds 100 characters.</summary>
    private static readonly string LongText = string.Join(' ', Enumerable.Repeat("twelve chars", 15));

    private static readonly Dictionary<string, string> None = [];

    private readonly List<string> files = [];

    private string CreateFile(string content)
    {
        var path = Path.GetTempFileName();
        files.Add(path);
        File.WriteAllText(path, content);
        return path;
    }

    [TestCleanup]
    public void DeleteFiles() => files.ForEach(File.Delete);

    private static Task<ToolResult> Format(params string[] arguments) => FormatWith(None, arguments);

    private static Task<ToolResult> FormatWith(Dictionary<string, string> settings, params string[] arguments)
        => Tool.FormatWithAsync(LongText, settings, ["-i", "MD", "-n", "Console", .. arguments]);

    private static int CountPosts(ToolResult result, string account)
        => JsonDocument.Parse(result.Output).RootElement.GetProperty("Summaries").GetProperty(account).GetProperty("Console").GetProperty("Posts").GetInt32();

    [TestMethod]
    public async Task SettingsAndCredentials_InSeparateFiles_WorkTogether()
    {
        var settings = CreateFile("""{ "$schema": "https://example.com", "NEWS": { "Console": { "MaxLength": 300 } }, "CLUB": { "Console": { "IfImageRefused": "skip" } } }""");
        var secrets = CreateFile($$"""{ "NEWS": { "Console": { "PrintPrefix": "{{Secret}}-news" } }, "CLUB": { "Console": { "PrintPrefix": "{{Secret}}-club" } } }""");

        var thread = await Format("--json-path", settings, "--json-path", secrets);
        var result = await Tool.PostAsync(thread.Output, None, "--json-path", settings, "--json-path", secrets);

        Assert.AreEqual(0, result.ExitCode, result.Errors);
        Assert.AreEqual(1, CountPosts(result, "NEWS"));
        Assert.AreEqual(2, CountPosts(result, "CLUB"));
        Assert.DoesNotContain(Secret, thread.Output + thread.Errors + result.Output);
        Assert.Contains($"{Secret}-news (", result.Errors, "The prefix should have been used");
    }

    /// <summary>The values begin in each way that the command line could misread.</summary>
    [TestMethod]
    public async Task EveryOption_CanBeRepeated_AndTheOrderIsKept()
    {
        var file = CreateFile("""{ "TEST": { "Console": { "PrintPrefix": "file>" } } }""");
        var thread = await Format();

        async Task<string> Prefix(params string[] arguments)
        {
            var result = await Tool.PostAsync(thread.Output, new() { ["TEST_Console_PrintPrefix"] = "variable>" }, [.. arguments, "--allow-partial"]);
            Assert.AreEqual(0, result.ExitCode, result.Errors);
            return result.Errors.Split('>')[0];
        }

        string[] json = ["--json-path", file, "--json-path", file, "-j", "{}", "--json-config", """{ "TEST": { "Console": { "MaxLength": 90 } } }"""];
        Assert.AreEqual("variable", await Prefix(json));
        Assert.AreEqual("-two", await Prefix([.. json, "--json-parameter", "$.TEST.Console.PrintPrefix: one>", "--json-parameter", "$.TEST.Console.PrintPrefix: -two>"]));
        Assert.AreEqual("three", await Prefix(["--json-parameter=TEST_Console_PrintPrefix: three>", .. json]));
    }

    [TestMethod]
    [DataRow("f, input-file", "-f", "a.md", "-f", "b.md")]
    [DataRow("n, networks", "-n", "AT", "-n", "Slack")]
    [DataRow("t, title", "-t", "One", "--title", "Two")]
    [DataRow("e, env-file", "--json-path", "a", "--json-path", "b", "-e", "a", "-e", "b")]
    public async Task OtherOptions_CannotBeRepeated(string expected, params string[] arguments)
    {
        var result = await Tool.FormatAsync(LongText, [.. arguments, "-i", "MD"]);

        Assert.AreEqual(1, result.ExitCode);
        Assert.AreEqual($"Error: Option '{expected}' can only be given once.", result.Errors.Trim());
    }

    /// <summary>JSON, then the file, then a variable.</summary>
    [TestMethod]
    public async Task EnvFile_OverridesJson_AndAVariableOverridesBoth()
    {
        var env = CreateFile("TEST_CONSOLE_PRINTPREFIX=file>\nTEST_Console_MaxLength=300\n");
        string[] options = ["-e", env, "-j", """{ "TEST": { "Console": { "PrintPrefix": "json>" } } }"""];

        var thread = await Format(options);
        var fromFile = await Tool.PostAsync(thread.Output, None, options);
        var fromVariable = await Tool.PostAsync(thread.Output, new() { ["TEST_Console_PrintPrefix"] = "variable>" }, options);

        Assert.AreEqual(1, CountPosts(fromFile, "TEST"));
        Assert.StartsWith("file>", fromFile.Errors);
        Assert.StartsWith("variable>", fromVariable.Errors);
    }

    /// <summary>A GitHub secret that isn't set arrives as a blank variable. The file can still refer to one.</summary>
    [TestMethod]
    public async Task BlankVariable_DoesNotHideTheEnvFile()
    {
        var env = CreateFile("TEST_Console_PrintPrefix=file${TEST_BLANK}>\nPRESENCE_ACCOUNTS=TEST\n");
        var blanks = new Dictionary<string, string> { ["TEST_Console_PrintPrefix"] = "", ["PRESENCE_ACCOUNTS"] = " ", ["PRESENCE_CONFIG_JSON"] = "", ["TEST_BLANK"] = "" };

        var result = await Tool.PostAsync((await Format()).Output, blanks, "-e", env);

        Assert.AreEqual(0, result.ExitCode, result.Errors);
        Assert.StartsWith("file>", result.Errors);
    }

    [TestMethod]
    public async Task AccountThatIsNotListed_IsAWarning()
    {
        var thread = await Format();

        var result = await Tool.PostAsync(thread.Output, new() { ["PRESENCE_ACCOUNTS"] = "NEWS" }, "-j", """{ "NEWS": { "Console": { "PrintPrefix": ">" } }, "CLUB": { "Console": { "PrintPrefix": ">" } } }""");

        Assert.AreEqual(0, result.ExitCode, result.Errors);
        Assert.Contains("Warning: CLUB is in the JSON configuration, but PRESENCE_ACCOUNTS doesn't list it. Nothing will be posted to it.", result.Errors);
    }

    [TestMethod]
    [DataRow("-j", $$"""{ "NEWS": { "Mastodon": { "Visiblity": "{{Secret}}" } } }""", "Setting not recognised: NEWS.Mastodon.Visiblity")]
    [DataRow("-j", $$"""{ "NEWS": { "Mastodon": { "Visibility": "{{Secret}}" } } }""", "NEWS.Mastodon.Visibility isn't valid")]
    [DataRow("-j", $"{{ {Secret}", "--json-config isn't valid JSON")]
    [DataRow("--json-parameter", Secret, "--json-parameter needs a path and a value")]
    [DataRow("--json-path", "missing.json", "Configuration file not found: missing.json")]
    public async Task Mistake_StopsBothTools_WithoutShowingTheValue(string option, string value, string expected)
    {
        var thread = await Format();

        foreach (var result in new[] { await Format(option, value), await Tool.PostAsync(thread.Output, None, option, value) })
        {
            Assert.AreEqual(1, result.ExitCode);
            Assert.StartsWith($"Error: {expected}", result.Errors);
            Assert.DoesNotContain(Secret, result.Errors + result.Output);
            Assert.AreEqual(string.Empty, result.Output);
        }
    }

    /// <summary>The formatting tool never needed the accounts to be right, so it leaves those mistakes to the posting tool.</summary>
    [TestMethod]
    public async Task VariablesThatAreNotForFormatting_ChangeNothing()
    {
        var variables = new Dictionary<string, string> { ["PRESENCE_ACCOUNTS"] = "TEST1,TEST1,TEST2", ["TEST1_AT_Password"] = Secret, ["TEST1_AT_AppPassword"] = Secret };

        var result = await FormatWith(variables);

        Assert.AreEqual(0, result.ExitCode, result.Errors);
        Assert.AreEqual((await Format()).Output, result.Output);
    }

    /// <summary>Otherwise, a post meant for a few people could become public because of a variable somewhere else.</summary>
    [TestMethod]
    public async Task SettingsFromTheThread_OverrideThePostingToolsOwn_ExceptForParameters()
    {
        using var server = new LocalServer();
        const string setting = "$.TEST.SlackWebhook.IfImageRefused";
        var thread = await Tool.FormatAsync($"Hello\n![A picture]({server.Url}/picture)", "-i", "MD", "-n", "SlackWebhook", "--json-parameter", $"{setting}: skip");
        var variables = new Dictionary<string, string>
        {
            ["PRESENCE_ACCOUNTS"] = "TEST",
            ["TEST_SlackWebhook_IncomingWebhookUrl"] = $"{server.Url}/webhook-that-refuses-images",
            ["TEST_SlackWebhook_IfImageRefused"] = "stop"
        };

        var skipped = await Tool.PostAsync(thread.Output, variables);
        var stopped = await Tool.PostAsync(thread.Output, variables, "--json-parameter", $"{setting}: stop");
        var cleared = await Tool.PostAsync(thread.Output, variables, "--json-parameter", $"{setting}: null");

        Assert.AreEqual(0, skipped.ExitCode, skipped.Errors);
        Assert.Contains($"Warning: TEST SlackWebhook: Image not posted: {server.Url}/picture.", skipped.Errors);
        Assert.AreEqual(1, stopped.ExitCode);
        Assert.AreEqual(1, cleared.ExitCode);
        Assert.AreEqual(stopped.Output, cleared.Output, "The default should apply, which is to stop");
    }
}
