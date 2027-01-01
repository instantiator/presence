using System.Text.RegularExpressions;
using NJsonSchema;
using Presence.SocialFormat.Lib.Config;

namespace Presence.Posting.Lib.Tests;

/// <summary>
/// Checks the JSON that people copy: the examples in <c>config/</c>, and each block of <c>json</c> in the documents.
///
/// Editors check it with the schema, and the tools with their own code, so it has to pass both.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class ConfigurationJsonTests
{
    /// <summary>
    /// Finds each block of JSON in a document. The parts of the pattern are:
    /// <list type="bullet">
    /// <item><c>^ *```json\r?\n</c> - the line that begins a block, which is indented if it's in a list</item>
    /// <item><c>(.*?)</c> - the JSON, as far as the first line that can end it</item>
    /// <item><c>^ *```</c> - the line that ends the block</item>
    /// </list>
    /// </summary>
    private static readonly Regex JsonBlock = new(@"^ *```json\r?\n(.*?)^ *```", RegexOptions.Multiline | RegexOptions.Singleline);

    /// <summary>Only found in JSON that isn't configuration: a thread, or what the posting tool prints.</summary>
    private static readonly string[] NotConfiguration = ["\"message\":", "\"Summaries\":", "\"Notifications\":"];

    private static JsonSchema schema = new();

    [ClassInitialize]
    public static async Task ReadSchema(TestContext _) => schema = await JsonSchema.FromJsonAsync(SchemaGenerator.Generate());

    private static List<string> FindProblems(string json)
    {
        var problems = schema.Validate(json).Select(problem => $"{problem}").ToList();
        try
        {
            _ = new AccountSettings(new Dictionary<string, string>(), jsonTexts: [json]);
        }
        catch (ArgumentException e)
        {
            problems.Add(e.Message);
        }
        return problems;
    }

    [TestMethod]
    public void Examples_AreValid()
    {
        var examples = Directory.GetFiles("config", "*.example.json");

        Assert.IsNotEmpty(examples);
        foreach (var example in examples) { Assert.IsEmpty(FindProblems(File.ReadAllText(example)), example); }
    }

    [TestMethod]
    public void Documents_HaveValidConfiguration()
    {
        var blocks = Directory.GetFiles("documents", "*.md", SearchOption.AllDirectories)
            .SelectMany(path => JsonBlock.Matches(File.ReadAllText(path)).Select(block => (Path: path, Json: block.Groups[1].Value)))
            .Where(block => !NotConfiguration.Any(block.Json.Contains))
            .ToList();

        Assert.IsNotEmpty(blocks);
        foreach (var (path, json) in blocks) { Assert.IsEmpty(FindProblems(json), $"{path}:\n{json}"); }
    }

    /// <summary>So that the tests above can fail. The schema and the tools should both refuse these.</summary>
    [TestMethod]
    [DataRow("""{ "NEWS": { "Mastdon": {} } }""", 1, DisplayName = "An empty network has no settings for the tools to refuse")]
    [DataRow("""{ "NEWS": { "Mastodon": { "Visiblity": "public" } } }""", 2)]
    [DataRow("""{ "NEWS": { "Mastodon": { "Visibility": "private" } } }""", 2)]
    [DataRow("""{ "NEWS": { "AT": { "MaxLength": 301 } } }""", 2)]
    [DataRow("""{ "NEWS": { "AT": { "MaxLength": "301" } } }""", 2)]
    [DataRow("""{ "NEWS": { "AT": { "Server": ["bsky.social"] } } }""", 2)]
    public void Mistakes_AreFound(string json, int expected) => Assert.HasCount(expected, FindProblems(json));
}
