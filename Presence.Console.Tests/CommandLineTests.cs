namespace Presence.Console.Tests;

/// <summary>Mistakes in the command line should be explained, and never change what the tools do.</summary>
[TestClass]
[TestCategory("Unit")]
public class CommandLineTests
{
    private const string Secret = "tOpSecret";

    /// <summary>Runs the formatting tool, with every option that it needs.</summary>
    private static Task<ToolResult> Format(params string[] arguments) => Tool.FormatAsync("Hello world", ["-i", "MD", "-n", "Console", .. arguments]);

    /// <summary>Runs the posting tool, with an account that works and one that can't connect.</summary>
    private static async Task<ToolResult> Post(params string[] arguments)
    {
        var thread = await Tool.FormatAsync("Hello world", "-i", "MD", "-n", "Console,SlackWebhook");
        return await Tool.PostAsync(thread.Output, new()
        {
            ["PRESENCE_ACCOUNTS"] = "TEST0,TEST1",
            ["TEST0_Console_PrintPrefix"] = "zero>",
            ["TEST1_SlackWebhook_IncomingWebhookUrl"] = Secret
        }, arguments);
    }

    private static void AssertRefused(ToolResult result, string expectedError)
    {
        Assert.AreEqual(1, result.ExitCode);
        Assert.AreEqual($"Error: {expectedError}\nTo see every option, use --help", result.Errors.Trim().ReplaceLineEndings("\n"));
        Assert.AreEqual(string.Empty, result.Output);
    }

    [TestMethod]
    [DataRow(true, "-p")]
    [DataRow(true, "-P", "--json-config", "{}")]
    [DataRow(true, "--allow-partial", "--json-config", "{}")]
    [DataRow(true, "-p", "true")]
    [DataRow(true, "--allow-partial=TRUE")]
    [DataRow(false)]
    [DataRow(false, "-p", "false")]
    [DataRow(false, "--allow-partial", "False", "--json-config", "{}")]
    [DataRow(false, "--allow-partial=false")]
    public async Task AllowPartial_IsTrueByItself_OrAsItSays(bool expected, params string[] arguments)
    {
        var result = await Post(arguments);

        Assert.AreEqual(expected, result.Errors.Contains("Hello world", StringComparison.Ordinal), result.Errors);
        Assert.AreNotEqual(expected, result.Errors.Contains("Nothing was posted", StringComparison.Ordinal), result.Errors);
    }

    [TestMethod]
    [DataRow("--allow-partial=yes")]
    [DataRow("--allow-partial=1")]
    [DataRow("-p", "flase")]
    [DataRow("-p", "")]
    [DataRow("-p=false")]
    public async Task AllowPartial_RefusesAnythingElse(params string[] arguments)
        => AssertRefused(await Post(arguments), "Option 'p, allow-partial' isn't valid. Use one of: true, false");

    [TestMethod]
    [DataRow("thread.md", "thread.md")]
    [DataRow("Two words", "-e", ".env", "Two", "words")]
    [DataRow("(not shown, in case it's secret)", $$"""{ "NEWS": "{{Secret}}" }""")]
    [DataRow("(not shown, in case it's secret)", $"$.NEWS.Mastodon.AccessToken: {Secret}")]
    public async Task WordThatIsNotPartOfAnOption_StopsBothTools(string expected, params string[] arguments)
    {
        var message = $"This isn't part of an option: {expected}. Put a value in quotes if it has spaces, and name a file with -f.";

        // These come before -n, which takes every word after it
        AssertRefused(await Tool.FormatAsync(string.Empty, [.. arguments, "-n", "Console"]), message);
        AssertRefused(await Post(arguments), message);
    }

    [TestMethod]
    public async Task TitleWithoutQuotes_IsRefused()
        => AssertRefused(await Format("-t", "Two", "words"), "This isn't part of an option: words. Put a value in quotes if it has spaces, and name a file with -f.");

    [TestMethod]
    [DataRow("e, env-file", "-e")]
    [DataRow("e, env-file", "-e", "")]
    [DataRow("e, env-file", "--env-file", "--json-config", "{}")]
    [DataRow("f, input-file", "-f")]
    [DataRow("f, input-file", "-f", "")]
    [DataRow("f, input-file", "--input-file", " ")]
    [DataRow("j, json-config", "-j")]
    [DataRow("json-path", "--json-path")]
    [DataRow("json-parameter", "--json-parameter", "-j", "{}")]
    public async Task OptionWithoutAValue_StopsBothTools(string expected, params string[] arguments)
    {
        AssertRefused(await Format(arguments), $"Option '{expected}' needs a value.");
        AssertRefused(await Post(arguments), $"Option '{expected}' needs a value.");
    }

    [TestMethod]
    [DataRow("t, title", "-t")]
    [DataRow("i, input-format", "-i")]
    [DataRow("o, output-format", "-o")]
    [DataRow("n, networks", "-n")]
    public async Task FormattingOptionWithoutAValue_IsRefused(string expected, string option)
        => AssertRefused(await Tool.FormatAsync(string.Empty, option == "-n" ? [option] : ["-n", "Console", option]), $"Option '{expected}' needs a value.");

    /// <summary>The parser would repeat all of each of these in its own errors.</summary>
    [TestMethod]
    [DataRow("Option 'json-config' has no value, or one that can't follow =. Put a space before the value instead.", $"--json-config= {Secret}")]
    [DataRow("Option 'json-config' has no value, or one that can't follow =. Put a space before the value instead.", $"--json-config={{\n{Secret}}}")]
    [DataRow("Option 'json-parameter' isn't recognised.", $"--json-parameter:$.NEWS.Mastodon.AccessToken:{Secret}")]
    [DataRow("Option 'access-token' isn't recognised.", "--access-token", Secret)]
    [DataRow("An option isn't recognised.", $"--$.NEWS.Mastodon.AccessToken:{Secret}")]
    public async Task MistakeThatMayHoldASecret_IsExplained_WithoutShowingIt(string expected, params string[] arguments)
    {
        AssertRefused(await Format(arguments), expected);
        AssertRefused(await Post(arguments), expected);
    }

    [TestMethod]
    public async Task NamesOfNetworksAndFormats_CanBeInAnyCase()
    {
        var result = await Tool.FormatAsync("Hello world", "-i", "md", "-n", "console,mastodon", "-o", "hr");

        Assert.AreEqual(0, result.ExitCode, result.Errors);
        Assert.Contains("Network: Console", result.Output);
        Assert.Contains("Network: Mastodon", result.Output);
    }

    [TestMethod]
    [DataRow("n, networks", "Console, AT, SlackWebhook, Mastodon, DiscordWebhook, Slack", "-n", "Mastdon")]
    [DataRow("n, networks", "Console, AT, SlackWebhook, Mastodon, DiscordWebhook, Slack", "-n", "1,0")]
    [DataRow("i, input-format", "JSON, MD", "-n", "AT", "-i", "1")]
    [DataRow("o, output-format", "JSON, MD, HR", "-n", "AT", "-o", "2")]
    [DataRow("i, input-format", "JSON, MD", "-n", "AT", "-i", "txt")]
    [DataRow("o, output-format", "JSON, MD, HR", "-n", "AT", "-o", "txt")]
    public async Task UnknownNetworkOrFormat_ListsWhatIsAllowed(string option, string allowed, params string[] arguments)
        => AssertRefused(await Tool.FormatAsync(string.Empty, arguments), $"Option '{option}' isn't valid. Use one of: {allowed}");

    [TestMethod]
    [DataRow("--help", "--input-file")]
    [DataRow("--version", "Presence.")]
    public async Task WhatWasAskedFor_IsPrintedToStandardOutput(string option, string expected)
    {
        foreach (var result in new[] { await Tool.FormatAsync(string.Empty, option), await Tool.PostAsync(string.Empty, [], option) })
        {
            Assert.AreEqual(0, result.ExitCode);
            Assert.Contains(expected, result.Output);
            Assert.AreEqual(string.Empty, result.Errors);
        }
    }
}
