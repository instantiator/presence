using System.Text.Json;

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
    [DataRow("Input file not found: missing.md", "-n", "AT", "-i", "JSON", "-f", "missing.md")]
    [DataRow("Please specify the input format with -i", "-n", "AT")]
    [DataRow("Standard input isn't the JSON expected", "-n", "AT", "-i", "JSON")]
    [DataRow("Supported constants", "-n", "NotANetwork")]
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
    [DataRow("--help")]
    [DataRow("--version")]
    public async Task AskingForInformation_Succeeds(string option)
    {
        Assert.AreEqual(0, (await Tool.FormatAsync(string.Empty, option)).ExitCode);
        Assert.AreEqual(0, (await Tool.PostAsync(string.Empty, [], option)).ExitCode);
    }
}
