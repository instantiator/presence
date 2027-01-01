using System.Text.Json;
using Presence.SocialFormat.Lib.Tests;

namespace Presence.Console.Tests;

[TestClass]
[TestCategory("Unit")]
public class FormatToolTests
{
    [TestMethod]
    public async Task ComposedThread_IsPrinted_AndSucceeds()
    {
        var result = await Tool.FormatAsync("Hello world", "-i", "MD", "-n", "Console,AT");

        Assert.AreEqual(0, result.ExitCode, result.Errors);
        Assert.IsTrue(JsonDocument.Parse(result.Output).RootElement.GetProperty("fullSuccess").GetBoolean());
        Assert.AreEqual(string.Empty, result.Errors);
    }

    [TestMethod]
    [DataRow("From the option", "--title", "From the option")]
    [DataRow("From the option", "-t", "From the option")]
    [DataRow("From a heading", "--title", " ")]
    [DataRow("From a heading")]
    public async Task Title_ComesFromTheOption_ThenTheMarkdown(string expected, params string[] arguments)
    {
        var result = await Tool.FormatAsync("# From a heading\n\nText.", ["-i", "MD", "-n", "DiscordWebhook", .. arguments]);

        Assert.AreEqual(0, result.ExitCode, result.Errors);
        var posts = JsonDocument.Parse(result.Output).RootElement.GetProperty("threads").GetProperty("discordWebhook").GetProperty("posts");
        Assert.AreEqual(expected, posts[0].GetProperty("title").GetString());
        Assert.IsFalse(posts[1].TryGetProperty("title", out _));
    }

    [TestMethod]
    [DataRow("Input file not found: missing.md", "-n", "AT", "-i", "JSON", "-f", "missing.md")]
    [DataRow("Please specify the input format with -i", "-n", "AT")]
    [DataRow("Standard input isn't the JSON expected", "-n", "AT", "-i", "JSON")]
    [DataRow("Allowed values, with capital letters as shown:", "-n", "NotANetwork")]
    [DataRow("Error: Each network can be given only once, but these are repeated: AT", "-n", "AT,Console,AT", "-i", "MD")]
    [DataRow("Required option 'n, networks' is missing")]
    public async Task Failure_IsExplainedInErrors_WithoutAStackTrace(string expected, params string[] arguments)
    {
        var result = await Tool.FormatAsync("Hello world", arguments);

        Assert.AreEqual(1, result.ExitCode);
        Assert.Contains(expected, result.Errors);
        Assert.DoesNotContain("   at ", result.Errors);
        Assert.AreEqual(string.Empty, result.Output);
    }

    [TestMethod]
    public async Task ThreadThatCannotBeComposed_IsPrinted_ButFails()
    {
        var result = await Tool.FormatAsync(Samples.TooManyTags, "-i", "MD", "-n", "Console,AT");

        Assert.AreEqual(1, result.ExitCode);
        Assert.Contains("The thread for AT couldn't be composed: Insufficient space", result.Errors);
        Assert.IsFalse(JsonDocument.Parse(result.Output).RootElement.GetProperty("fullSuccess").GetBoolean());
    }

    [TestMethod]
    public async Task MissingLink_IsReported()
    {
        using var server = new LocalServer();

        var result = await Tool.FormatAsync($"[text]({server.Url}/missing)", "-i", "MD", "-n", "AT");

        Assert.AreEqual(1, result.ExitCode);
        Assert.Contains($"Link not found: {server.Url}/missing", result.Errors);
    }

    [TestMethod]
    [DataRow("--help")]
    [DataRow("--version")]
    public async Task AskingForInformation_Succeeds(string option)
    {
        Assert.AreEqual(0, (await Tool.FormatAsync(string.Empty, option)).ExitCode);
        Assert.AreEqual(0, (await Tool.PostAsync(string.Empty, [], option)).ExitCode);
    }
}
