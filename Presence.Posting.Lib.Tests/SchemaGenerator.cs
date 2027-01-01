using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Xml.Linq;
using Presence.Posting.Lib.Connections;
using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Config;
using Presence.SocialFormat.Lib.Networks;

namespace Presence.Posting.Lib.Tests;

/// <summary>
/// Writes the JSON schema for configuration files, <c>docs/presence.schema.json</c>, from <see cref="SettingTypes"/>.
///
/// It's here, and not in a library, so that it isn't published to users.
/// </summary>
internal static class SchemaGenerator
{
    private static readonly JsonSerializerOptions Layout = new()
    {
        WriteIndented = true,
        NewLine = "\n", // the same on every system
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping // keeps apostrophes readable
    };

    private static readonly XDocument Comments = XDocument.Load(Path.Combine(AppContext.BaseDirectory, "Presence.SocialFormat.Lib.xml"));

    /// <summary>The whole file.</summary>
    public static string Generate() => new JsonObject
    {
        ["$schema"] = "http://json-schema.org/draft-07/schema#",
        ["$id"] = "https://instantiator.dev/presence/presence.schema.json",
        ["title"] = "Presence configuration",
        ["description"] = "Accounts to post to, then their networks, then settings. Nothing is required, as settings can be divided between files. "
            + "The Presence tools check that each account is complete, once every file is combined. Names here have to match capital letters, though the tools ignore them. "
            + "A blank value is ignored. null clears a value from a file or other source that came before. "
            + "See https://instantiator.dev/presence/guides/configuration.html",
        ["type"] = "object",
        ["properties"] = new JsonObject
        {
            ["$schema"] = Text("The address of this schema, so that your editor can check the file. The tools ignore it."),
            [AccountSettings.AccountsName] = Text("The accounts to post to, separated by commas, eg. NEWS,CLUB. Default: every account in the JSON.")
        },
        ["additionalProperties"] = new JsonObject { ["$ref"] = "#/definitions/account" },
        ["definitions"] = new JsonObject
        {
            ["account"] = Group("An account. Choose any name for it, eg. NEWS.", Enum.GetValues<SocialNetwork>().Select(network => KeyValuePair.Create<string, JsonNode?>($"{network}", ForNetwork(network))))
        }
    }.ToJsonString(Layout) + "\n";

    private static JsonObject ForNetwork(SocialNetwork network)
    {
        var required = RequiredBy(network);
        var settings = SettingTypes.For(network)
            .OrderByDescending(type => type.IsCredential)
            .Select(type => KeyValuePair.Create<string, JsonNode?>(type.Name, ForSetting(network, type, required.Contains(type.Name))));
        return Group(DescriptionOf(network), settings);
    }

    private static JsonObject ForSetting(SocialNetwork network, SettingType type, bool required)
    {
        var description = type.Description;
        if (required) { description += " Required to post."; }
        if (type.Default != null) { description += $" Default: {type.Default(network)}."; }

        if (type.Name == SettingTypes.MaxLength) { return Length(description, SettingTypes.LongestPost(network)); }
        return type.Values.Count == 0
            ? Text(description)
            : new JsonObject { ["description"] = description, ["enum"] = new JsonArray([.. Booleans(type.Values), .. type.Values.Select(value => JsonValue.Create(value)), string.Empty, null]) };
    }

    private static JsonObject Text(string description) => new() { ["description"] = description, ["type"] = OrNull("string") };

    /// <summary>The tools ignore a blank, and null clears a setting, so every setting can be either.</summary>
    private static JsonArray OrNull(string type) => [type, "null"];

    /// <summary>An object that can only have these properties.</summary>
    private static JsonObject Group(string description, IEnumerable<KeyValuePair<string, JsonNode?>> properties) => new()
    {
        ["description"] = description,
        ["type"] = "object",
        ["additionalProperties"] = false,
        ["properties"] = new JsonObject(properties)
    };

    /// <summary><c>true</c> and <c>false</c> can be written with or without quotes.</summary>
    private static IEnumerable<JsonNode> Booleans(IEnumerable<string> values)
        => values.Where(value => bool.TryParse(value, out _)).Select(value => JsonValue.Create(bool.Parse(value)));

    /// <summary>A whole number from 1, with or without quotes, or a blank.</summary>
    private static JsonObject Length(string description, int? longest)
    {
        var number = new JsonObject { ["type"] = OrNull("integer"), ["minimum"] = 1 };
        if (longest != null) { number["maximum"] = longest; }

        return new()
        {
            ["description"] = description + (longest == null ? " It can be higher, if the network allows it." : " It can't be higher."),
            ["anyOf"] = new JsonArray(number, new JsonObject { ["type"] = "string", ["pattern"] = longest == null ? "^([1-9][0-9]*)?$" : UpTo($"{longest}") })
        };
    }

    /// <summary>A pattern for the whole numbers from 1 to one with two digits or more, or a blank.</summary>
    private static string UpTo(string longest)
    {
        // Numbers of the same length are lower if they have a lower digit, after the same beginning
        var lower = longest
            .Select((digit, index) => (Lowest: index == 0 ? '1' : '0', Digit: digit, Index: index))
            .Where(place => place.Digit > place.Lowest)
            .Select(place => $"{longest[..place.Index]}[{place.Lowest}-{(char)(place.Digit - 1)}][0-9]{{{longest.Length - place.Index - 1}}}");
        return $"^({string.Join('|', [$"[1-9][0-9]{{0,{longest.Length - 2}}}", .. lower, longest])})?$";
    }

    /// <summary>The network's summary in <see cref="SocialNetwork"/>, on one line.</summary>
    private static string DescriptionOf(SocialNetwork network)
    {
        var summary = Comments.Descendants("member").Single(member => member.Attribute("name")?.Value == $"F:{typeof(SocialNetwork).FullName}.{network}").Element("summary")!.Value;
        return string.Join(' ', summary.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
    }

    /// <summary>The names of the settings that a network can't do without. Only an account can say, so this creates one.</summary>
    private static IEnumerable<string> RequiredBy(SocialNetwork network)
    {
        var everything = SettingTypes.For(network).ToDictionary(type => Enum.Parse<NetworkCredentialType>(type.Name), type => (string?)(type.Values.Count > 0 ? type.Values[0] : "1"));
        var connection = (AbstractNetworkConnection)ConnectionFactory.CreateConnection("ANY", network, everything);
        return ((AbstractNetworkAccount)connection.Account).RequiredCredentials.Select(type => $"{type}");
    }
}
