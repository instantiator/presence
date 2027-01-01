using System.Text.Json;
using System.Text.RegularExpressions;
using Presence.SocialFormat.Lib.Config;
using Presence.SocialFormat.Lib.Networks;

namespace Presence.SocialFormat.Lib.Tests;

/// <summary>
/// Checks that the published JSON schema agrees with the settings that the tools accept.
///
/// If one of these fails, a setting was added or changed in <see cref="SettingTypes"/> or <c>docs/presence.schema.json</c>, but not both.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class SchemaTests
{
    private static readonly JsonElement Schema = JsonSerializer.Deserialize<JsonElement>(File.ReadAllText("presence.schema.json"));
    private static readonly JsonElement Networks = Schema.GetProperty("definitions").GetProperty("account").GetProperty("properties");

    private static List<string> NamesIn(JsonElement element) => element.EnumerateObject().Select(property => property.Name).Order().ToList();

    private static JsonElement SettingsOf(SocialNetwork network) => Networks.GetProperty($"{network}").GetProperty("properties");

    /// <summary>Every setting for every network, and what the schema says about it.</summary>
    private static IEnumerable<(SocialNetwork Network, SettingType Type, JsonElement Described)> AllSettings()
        => Enum.GetValues<SocialNetwork>().SelectMany(network => SettingTypes.For(network).Select(type => (network, type, SettingsOf(network).GetProperty(type.Name))));

    /// <summary>Validators ignore a keyword that they don't know, so a misspelt one would turn off its rule. Add any new one here.</summary>
    [TestMethod]
    public void Keywords_AreSpeltCorrectly_AndValuesAreNotRepeated()
    {
        string[] known = ["$schema", "$id", "$ref", "title", "description", "type", "properties", "additionalProperties", "definitions", "anyOf", "enum", "minimum", "maximum", "pattern"];
        Check(Schema);

        void Check(JsonElement schema)
        {
            if (schema.ValueKind != JsonValueKind.Object) { return; }
            foreach (var keyword in schema.EnumerateObject())
            {
                Assert.Contains(keyword.Name, known);
                switch (keyword.Name)
                {
                    case "properties" or "definitions": keyword.Value.EnumerateObject().ToList().ForEach(named => Check(named.Value)); break;
                    case "anyOf": keyword.Value.EnumerateArray().ToList().ForEach(Check); break;
                    case "additionalProperties": Check(keyword.Value); break;
                    case "enum": CollectionAssert.AllItemsAreUnique(keyword.Value.EnumerateArray().Select(value => value.GetRawText()).ToList()); break;
                }
            }
        }
    }

    [TestMethod]
    public void NetworksAndSettings_AreTheSame()
    {
        Assert.AreSequenceEqual(Enum.GetNames<SocialNetwork>().Order(), NamesIn(Networks));
        foreach (var network in Enum.GetValues<SocialNetwork>())
        {
            Assert.AreSequenceEqual(SettingTypes.For(network).Select(type => type.Name).Order(), NamesIn(SettingsOf(network)), $"{network}");
        }
    }

    /// <summary>The tools ignore a blank, and null clears a setting. They come last, so that editors suggest real values first.</summary>
    [TestMethod]
    public void EverySetting_CanBeBlankOrNull()
    {
        foreach (var (network, type, described) in AllSettings())
        {
            if (described.TryGetProperty("enum", out var values))
            {
                Assert.AreSequenceEqual(["\"\"", "null"], values.EnumerateArray().Select(value => value.GetRawText()).TakeLast(2), $"{network}.{type.Name}");
                continue;
            }

            Assert.Contains("\"null\"", described.GetRawText(), $"{network}.{type.Name}");
            if (type.Name == SettingTypes.MaxLength) { Assert.MatchesRegex(described.GetProperty("anyOf")[1].GetProperty("pattern").GetString()!, string.Empty); }
        }
    }

    /// <summary>Blanks and null are left out, as the tools accept them for every setting.</summary>
    [TestMethod]
    public void Values_AreTheSame()
    {
        foreach (var (network, type, described) in AllSettings())
        {
            var values = described.TryGetProperty("enum", out var listed) ? listed.EnumerateArray().Select(value => value.ToString().ToLowerInvariant()).Where(value => value != string.Empty).Distinct() : [];

            Assert.AreSequenceEqual(type.Values.Order(), values.Order(), $"{network}.{type.Name}");
        }
    }

    [TestMethod]
    public void LongestPosts_AreTheSame()
    {
        foreach (var (network, type, described) in AllSettings().Where(setting => setting.Type.Name == SettingTypes.MaxLength))
        {
            var number = described.GetProperty("anyOf")[0];
            var text = described.GetProperty("anyOf")[1].GetProperty("pattern").GetString()!;
            var maximum = number.TryGetProperty("maximum", out var most) ? most.GetInt32() : int.MaxValue - 1;

            foreach (var length in new[] { 0, 1, maximum, maximum + 1 })
            {
                var allowed = type.FindProblem(network, $"{length}") == null;
                Assert.AreEqual(allowed, length >= number.GetProperty("minimum").GetInt32() && (length <= maximum || maximum == int.MaxValue - 1), $"{network}: {length}");
                Assert.AreEqual(allowed, Regex.IsMatch($"{length}", text), $"{network}: \"{length}\"");
            }
            Assert.Contains($"Default: {ComposerFactory.ForNetwork(network).PostRules.MaxLength}.", described.GetProperty("description").GetString()!);
        }
    }

    /// <summary>Files are layered, so only the tools can tell if something is missing.</summary>
    [TestMethod]
    public void NothingIsRequired_ButNothingElseIsAllowed()
    {
        Assert.DoesNotContain("\"required\"", Schema.GetRawText());
        Assert.IsFalse(Schema.GetProperty("definitions").GetProperty("account").GetProperty("additionalProperties").GetBoolean());
        Assert.IsTrue(Networks.EnumerateObject().All(network => !network.Value.GetProperty("additionalProperties").GetBoolean()));
    }

    /// <summary>Settings that aren't credentials are written in the formatted thread, so they can't be secret.</summary>
    [TestMethod]
    public void EverySetting_IsDescribed_AndOnlyCredentialsAreSecret()
    {
        foreach (var (network, type, described) in AllSettings())
        {
            var description = described.GetProperty("description").GetString()!;

            Assert.AreNotEqual(string.Empty, description, $"{network}.{type.Name}");
            Assert.IsTrue(type.IsCredential || !description.StartsWith("Secret", StringComparison.Ordinal), $"{network}.{type.Name}");
        }
    }
}
