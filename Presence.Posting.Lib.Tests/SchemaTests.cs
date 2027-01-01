using System.Text.Json;
using System.Text.RegularExpressions;
using Presence.SocialFormat.Lib.Config;
using Presence.SocialFormat.Lib.Networks;

namespace Presence.Posting.Lib.Tests;

/// <summary>Checks the published JSON schema, which <see cref="SchemaGenerator"/> writes.</summary>
[TestClass]
[TestCategory("Unit")]
public class SchemaTests
{
    private static readonly JsonElement Schema = JsonSerializer.Deserialize<JsonElement>(SchemaGenerator.Generate());

    /// <summary>Every keyword that the schema uses. Add any new one here.</summary>
    private static readonly string[] KnownKeywords = ["$schema", "$id", "$ref", "title", "description", "type", "properties", "additionalProperties", "definitions", "anyOf", "enum", "minimum", "maximum", "pattern"];

    private static readonly JsonElement Networks = Schema.GetProperty("definitions").GetProperty("account").GetProperty("properties");

    /// <summary><c>scripts/update-schema.sh</c> runs this with the path of the file, to write it instead.</summary>
    [TestMethod]
    public void Schema_IsUpToDate()
    {
        if (Environment.GetEnvironmentVariable("UPDATE_SCHEMA_PATH") is { Length: > 0 } path)
        {
            File.WriteAllText(path, SchemaGenerator.Generate());
            return;
        }

        // Git can change the line endings on Windows
        var published = File.ReadAllText("presence.schema.json").ReplaceLineEndings("\n");
        Assert.AreEqual(SchemaGenerator.Generate(), published, "docs/presence.schema.json isn't what the code generates. Run scripts/update-schema.sh");
    }

    /// <summary>Validators ignore a keyword that they don't know, so a misspelt one would turn off its rule.</summary>
    [TestMethod]
    public void Keywords_AreSpeltCorrectly_AndValuesAreNotRepeated() => CheckKeywords(Schema);

    /// <summary>Checks a schema, and then each schema inside it.</summary>
    private static void CheckKeywords(JsonElement schema)
    {
        if (schema.ValueKind != JsonValueKind.Object) { return; }
        foreach (var keyword in schema.EnumerateObject())
        {
            Assert.Contains(keyword.Name, KnownKeywords);
            switch (keyword.Name)
            {
                case "properties" or "definitions": keyword.Value.EnumerateObject().ToList().ForEach(named => CheckKeywords(named.Value)); break;
                case "anyOf": keyword.Value.EnumerateArray().ToList().ForEach(CheckKeywords); break;
                case "additionalProperties": CheckKeywords(keyword.Value); break;
                case "enum": CollectionAssert.AllItemsAreUnique(keyword.Value.EnumerateArray().Select(value => value.GetRawText()).ToList()); break;
            }
        }
    }

    /// <summary>The tools ignore a blank, and null clears a setting. In a list they come last, so that editors suggest real values first.</summary>
    [TestMethod]
    public void EverySetting_CanBeBlankOrNull()
    {
        foreach (var setting in Networks.EnumerateObject().SelectMany(network => network.Value.GetProperty("properties").EnumerateObject()))
        {
            if (setting.Value.TryGetProperty("enum", out var values))
            {
                Assert.AreSequenceEqual(["\"\"", "null"], values.EnumerateArray().Select(value => value.GetRawText()).TakeLast(2), setting.Name);
                continue;
            }

            Assert.Contains("\"null\"", setting.Value.GetRawText(), setting.Name);
            if (setting.Name == SettingTypes.MaxLength) { Assert.MatchesRegex(setting.Value.GetProperty("anyOf")[1].GetProperty("pattern").GetString()!, string.Empty); }
        }
    }

    /// <summary>The pattern and the largest number are written differently, so each is checked against the tools' own answer.</summary>
    [TestMethod]
    public void MaxLength_AllowsTheSameAsTheTools()
    {
        foreach (var network in Enum.GetValues<SocialNetwork>())
        {
            var allowed = Networks.GetProperty($"{network}").GetProperty("properties").GetProperty(SettingTypes.MaxLength).GetProperty("anyOf");
            var maximum = allowed[0].TryGetProperty("maximum", out var most) ? most.GetInt32() : int.MaxValue;
            var pattern = new Regex(allowed[1].GetProperty("pattern").GetString()!);

            foreach (var length in Enumerable.Range(0, 10_001))
            {
                var expected = SettingTypes.Find(network, SettingTypes.MaxLength)!.FindProblem(network, $"{length}") == null;
                Assert.AreEqual(expected, length >= allowed[0].GetProperty("minimum").GetInt32() && length <= maximum, $"{network}: {length}");
                Assert.AreEqual(expected, pattern.IsMatch($"{length}"), $"{network}: \"{length}\"");
            }
        }
    }

    /// <summary>Settings that aren't credentials are written in the formatted thread, so they can't be secret.</summary>
    [TestMethod]
    public void OnlyCredentials_AreSecret()
        => Assert.IsTrue(SettingTypes.All.All(type => type.IsCredential || !type.Description.StartsWith("Secret", StringComparison.Ordinal)));
}
