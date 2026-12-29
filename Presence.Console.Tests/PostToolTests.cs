using System.Text.Json;
using Presence.SocialFormat.Lib.Tests;

namespace Presence.Console.Tests;

[TestClass]
[TestCategory("Unit")]
public class PostToolTests
{
    /// <summary>Stands for a credential, which must never be printed.</summary>
    private const string Secret = "tOpSecret";

    /// <summary>Appears once in the errors for each post made to the Console network.</summary>
    private const string Posted = "Hello world";

    private static readonly Dictionary<string, string> OneAccount = new()
    {
        ["PRESENCE_ACCOUNTS"] = "TEST0",
        ["TEST0_Console_PrintPrefix"] = "zero>"
    };

    private static async Task<string> Format(string networks)
        => (await Tool.FormatAsync(Posted, "-i", "MD", "-n", networks)).Output;

    private static JsonElement Summary(ToolResult result, string account, string network)
        => JsonDocument.Parse(result.Output).RootElement.GetProperty("Summaries").GetProperty(account).GetProperty(network);

    private static void AssertNothingPosted(ToolResult result, string expectedError)
    {
        Assert.AreEqual(1, result.ExitCode);
        Assert.Contains(expectedError, result.Errors);
        Assert.DoesNotContain(Posted, result.Errors);
        Assert.DoesNotContain(Secret, result.Errors + result.Output);
        Assert.DoesNotContain("   at ", result.Errors);
    }

    [TestMethod]
    public async Task EveryAccount_IsPostedTo_ThenDisconnected()
    {
        var settings = new Dictionary<string, string>(OneAccount)
        {
            ["PRESENCE_ACCOUNTS"] = "TEST0, TEST1",
            ["TEST1_CONSOLE_PRINTPREFIX"] = "one>"
        };

        var result = await Tool.PostAsync(await Format("Console"), settings);

        Assert.AreEqual(0, result.ExitCode, result.Errors);
        Assert.IsTrue(Summary(result, "TEST0", "Console").GetProperty("Success").GetBoolean());
        Assert.IsTrue(Summary(result, "TEST1", "Console").GetProperty("Success").GetBoolean());
        Assert.AreEqual(0, Summary(result, "TEST0", "Console").GetProperty("Notifications").GetArrayLength());
        Assert.Contains("zero> Disconnect", result.Errors);
        Assert.Contains("one> Disconnect", result.Errors);
    }

    [TestMethod]
    public async Task PunctuationAfterALink_ReachesThePost()
    {
        using var server = new LocalServer();
        var thread = await Tool.FormatAsync($"See ([docs]({server.Url}/page)).", "-i", "MD", "-n", "Console");

        var result = await Tool.PostAsync(thread.Output, OneAccount);

        Assert.Contains("See (docs).", result.Errors);
    }

    [TestMethod]
    [DataRow("MD", "Hello world #tag")]
    [DataRow("JSON", """{ "message": [{ "text": "Hello world" }], "tags": [{ "text": "tag", "snippetType": "tag" }] }""")]
    public async Task ThreadFromTheFormatter_CanBePosted(string format, string input)
    {
        var thread = await Tool.FormatAsync(input, "-i", format, "-n", "Console");
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path, thread.Output);

            var fromStandardInput = await Tool.PostAsync(thread.Output, OneAccount);
            var fromFile = await Tool.PostAsync(string.Empty, OneAccount, "-f", path);

            foreach (var result in (ToolResult[])[fromStandardInput, fromFile])
            {
                Assert.AreEqual(0, result.ExitCode, result.Errors);
                Assert.Contains("Hello world\n#tag\n", result.Errors);
            }
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public async Task JsonConfig_IsUsed()
    {
        var result = await Tool.PostAsync(await Format("Console"), [], "-j", JsonSerializer.Serialize(OneAccount));

        Assert.AreEqual(0, result.ExitCode, result.Errors);
        Assert.IsTrue(Summary(result, "TEST0", "Console").GetProperty("Success").GetBoolean());
    }

    [TestMethod]
    public async Task ThreadThatDidNotCompose_IsNotPosted()
    {
        var thread = await Tool.FormatAsync(Samples.TooManyTags, "-i", "MD", "-n", "Console,AT");

        AssertNothingPosted(await Tool.PostAsync(thread.Output, OneAccount), "AT: Insufficient space");
    }

    [TestMethod]
    [DataRow("", "Standard input contains no data")]
    [DataRow("# Markdown", "Standard input isn't the JSON expected")]
    public async Task InputThatIsNotAThread_IsExplained(string input, string expected)
        => AssertNothingPosted(await Tool.PostAsync(input, OneAccount), expected);

    [TestMethod]
    [DataRow("TEST1_AT_AccountName", "someone", "Missing credential: TEST1_AT_AppPassword")]
    [DataRow("TEST1_AT_Password", Secret, "Credential not recognised: TEST1_AT_Password")]
    [DataRow("TEST1_SlackWebhook_AppPassword", Secret, "Unexpected credential: TEST1_SlackWebhook_AppPassword")]
    [DataRow("TEST1_SlackWebhook_IncomingWebhookUrl", "", "Missing credential: TEST1_SlackWebhook_IncomingWebhookUrl")]
    [DataRow("TEST_AT_AccountName", "someone", "No credentials found for account: TEST1")]
    public async Task AccountSetUpWrongly_StopsEveryPost(string name, string value, string expected)
    {
        var settings = new Dictionary<string, string>(OneAccount) { ["PRESENCE_ACCOUNTS"] = "TEST0,TEST1", [name] = value };

        AssertNothingPosted(await Tool.PostAsync(await Format("Console"), settings), expected);
    }

    [TestMethod]
    [DataRow(Secret)]
    [DataRow("ftp://example.com/" + Secret)]
    public async Task AccountThatCannotConnect_StopsEveryPost_AndIsInTheSummary(string webhook)
    {
        var settings = new Dictionary<string, string>(OneAccount)
        {
            ["PRESENCE_ACCOUNTS"] = "TEST0,TEST1",
            ["TEST1_SlackWebhook_IncomingWebhookUrl"] = webhook
        };

        var result = await Tool.PostAsync(await Format("Console,SlackWebhook"), settings);

        AssertNothingPosted(result, "Nothing was posted, because not every account could connect. Use --allow-partial");
        Assert.Contains("Invalid credential: IncomingWebhookUrl", Summary(result, "TEST1", "SlackWebhook").GetProperty("ExceptionMessage").GetString()!);
    }

    [TestMethod]
    [DataRow("-p")]
    [DataRow("--allow-partial")]
    public async Task AccountThatCannotConnect_WithAllowPartial_StopsOnlyItself(string option)
    {
        var settings = new Dictionary<string, string>(OneAccount)
        {
            ["PRESENCE_ACCOUNTS"] = "TEST1,TEST0",
            ["TEST1_SlackWebhook_IncomingWebhookUrl"] = Secret
        };

        var result = await Tool.PostAsync(await Format("Console,SlackWebhook"), settings, option);

        Assert.AreEqual(1, result.ExitCode);
        Assert.Contains(Posted, result.Errors);
        Assert.IsTrue(Summary(result, "TEST0", "Console").GetProperty("Success").GetBoolean());
        Assert.Contains("Invalid credential: IncomingWebhookUrl", Summary(result, "TEST1", "SlackWebhook").GetProperty("ExceptionMessage").GetString()!);
    }

    [TestMethod]
    public async Task AllowPartial_DoesNotCoverAnAccountSetUpWrongly()
    {
        var settings = new Dictionary<string, string>(OneAccount) { ["PRESENCE_ACCOUNTS"] = "TEST0,TEST1" };

        AssertNothingPosted(await Tool.PostAsync(await Format("Console"), settings, "-p"), "No credentials found for account: TEST1");
    }

    [TestMethod]
    public async Task ThreadThatStopsPartWay_ListsThePostsThatWereSent()
    {
        using var server = new LocalServer();
        var settings = new Dictionary<string, string>
        {
            ["PRESENCE_ACCOUNTS"] = "TEST0",
            ["TEST0_SlackWebhook_IncomingWebhookUrl"] = $"{server.Url}/webhook-that-breaks"
        };
        var thread = await Tool.FormatAsync("One\n\nTwo\n\nThree", "-i", "MD", "-n", "SlackWebhook");

        var result = await Tool.PostAsync(thread.Output, settings);

        Assert.AreEqual(1, result.ExitCode);
        var summary = Summary(result, "TEST0", "SlackWebhook");
        Assert.IsFalse(summary.GetProperty("Success").GetBoolean());
        Assert.AreEqual(1, summary.GetProperty("Posts").GetInt32());
        Assert.AreEqual(1, summary.GetProperty("PostReferences").GetArrayLength());
        Assert.StartsWith("Posting stopped after 1 of 3 posts: ", summary.GetProperty("ExceptionMessage").GetString());
    }

    /// <summary>Posts to a stand-in for Slack, with an image that a webhook can't send in the first post.</summary>
    private static async Task<(ToolResult Result, string Warning)> PostLocalImage(string webhookPath)
    {
        using var server = new LocalServer();
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.png");
        var address = $"file://{path}";
        await File.WriteAllBytesAsync(path, []);
        try
        {
            var settings = new Dictionary<string, string>
            {
                ["PRESENCE_ACCOUNTS"] = "TEST0",
                ["TEST0_SlackWebhook_IncomingWebhookUrl"] = $"{server.Url}/{webhookPath}"
            };
            var thread = await Tool.FormatAsync($"One\n![A picture]({address})\n\nTwo", "-i", "MD", "-n", "SlackWebhook");

            var result = await Tool.PostAsync(thread.Output, settings);
            return (result, $"Image not posted: {address}. A Slack webhook can only show images that are on the web (https://...). To post this one, use the Slack network.");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public async Task ImageThatCannotBePosted_IsAWarning_InTheSummaryAndErrors()
    {
        var (result, warning) = await PostLocalImage("webhook");

        Assert.AreEqual(0, result.ExitCode, result.Errors);
        Assert.Contains($"Warning: TEST0 SlackWebhook: {warning}", result.Errors);
        var notification = Summary(result, "TEST0", "SlackWebhook").GetProperty("Notifications").EnumerateArray().Single();
        Assert.AreEqual(warning, notification.GetProperty("Message").GetString());
        Assert.AreEqual("Warning", notification.GetProperty("Severity").GetString());
        Assert.AreEqual("ImageUpload", notification.GetProperty("NotificationType").GetString());
    }

    [TestMethod]
    public async Task ThreadThatStopsPartWay_KeepsItsWarnings()
    {
        var (result, warning) = await PostLocalImage("webhook-that-breaks");

        Assert.AreEqual(1, result.ExitCode);
        Assert.Contains(warning, result.Errors);
        Assert.AreEqual(1, Summary(result, "TEST0", "SlackWebhook").GetProperty("Notifications").GetArrayLength());
    }

    [TestMethod]
    public async Task AccountWithTwoNetworks_HasASummaryForEach_AndFailsIfEitherFails()
    {
        // The thread is only formatted for one of the account's networks
        var settings = new Dictionary<string, string>(OneAccount)
        {
            ["TEST0_SlackWebhook_IncomingWebhookUrl"] = "https://example.com/" + Secret
        };

        var result = await Tool.PostAsync(await Format("Console"), settings);

        Assert.AreEqual(1, result.ExitCode);
        Assert.IsTrue(Summary(result, "TEST0", "Console").GetProperty("Success").GetBoolean());
        var slack = Summary(result, "TEST0", "SlackWebhook");
        Assert.IsFalse(slack.GetProperty("Success").GetBoolean());
        Assert.Contains("No thread was formatted for SlackWebhook", slack.GetProperty("ExceptionMessage").GetString()!);
    }

    [TestMethod]
    public async Task MissingEnvFile_StopsEveryPost()
        => AssertNothingPosted(await Tool.PostAsync(await Format("Console"), OneAccount, "-e", "missing.conf"), "Environment file not found: missing.conf");

    [TestMethod]
    [DataRow("accounts.conf")]
    [DataRow("accounts")]
    public async Task EnvFile_IsFoundInTheCurrentFolder(string name)
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}-{name}");
        try
        {
            await File.WriteAllLinesAsync(path, OneAccount.Select(setting => $"{setting.Key}={setting.Value}"));

            var result = await Tool.PostAsync(await Format("Console"), [], "-e", Path.GetFileName(path));

            Assert.AreEqual(0, result.ExitCode, result.Errors);
            Assert.IsTrue(Summary(result, "TEST0", "Console").GetProperty("Success").GetBoolean());
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public async Task InvalidEnvFile_GivesTheLine_ButNotItsContent()
    {
        var path = Path.GetTempFileName();
        try
        {
            await File.WriteAllTextAsync(path, $"TEST9_Console_PrintPrefix=nine>\n{Secret}\n");

            var result = await Tool.PostAsync(await Format("Console"), OneAccount, "-e", path);

            AssertNothingPosted(result, "Check: line 2, col 1");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [TestMethod]
    public async Task InvalidJsonConfig_GivesTheLine_ButNotItsContent()
    {
        var result = await Tool.PostAsync(await Format("Console"), [], "-j", $"{{ \"TEST1_AT_AppPassword\": {Secret} }}");

        AssertNothingPosted(result, "Check line 1");
    }
}
