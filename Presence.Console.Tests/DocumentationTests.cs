using System.Text.RegularExpressions;

namespace Presence.Console.Tests;

/// <summary>
/// Checks that each tool's page lists the options that the tool really has.
///
/// If one of these fails, add or remove a row in the "Options" table of the page that it names.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class DocumentationTests
{
    [TestMethod]
    public async Task FormattingToolsPage_ListsEveryOption()
        => AssertSameOptions((await Tool.FormatAsync(string.Empty, "--help")).Output, "presence-social-format-console.md");

    [TestMethod]
    public async Task PostingToolsPage_ListsEveryOption()
        => AssertSameOptions((await Tool.PostAsync(string.Empty, [], "--help")).Output, "presence-posting-console.md");

    /// <summary>Compares short and long names, eg. <c>-f, --input-file</c>, which begin a line of the help, and a row of the page's table.</summary>
    private static void AssertSameOptions(string help, string page)
    {
        var inHelp = Regex.Matches(help, @"^  ((-\w, )?--[\w-]+)", RegexOptions.Multiline).Select(match => match.Groups[1].Value).ToList();
        var inPage = Regex.Matches(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "docs", page)), @"^\| ((`-\w`, )?`--[\w-]+`) \|", RegexOptions.Multiline)
            .Select(match => match.Groups[1].Value.Replace("`", string.Empty, StringComparison.Ordinal));

        Assert.Contains("--help", inHelp, "The help should list options");
        Assert.AreSequenceEqual(inHelp.Order(), inPage.Order(), page);
    }
}
