using System.Text.Json;
using Presence.SocialFormat.Lib.Networks;

namespace Presence.SocialFormat.Lib.Config;

/// <summary>
/// Reads settings written as JSON, and gives each its long name, eg. <c>NEWS_Mastodon_MaxLength</c>.
///
/// NB. Errors say where a problem is, but never repeat a value, as it may be secret.
/// </summary>
internal static class JsonSettings
{
    /// <summary>Reads an object that holds accounts, then their networks, then settings. It can also hold long names.</summary>
    /// <param name="json">The JSON. If it's blank, there are no settings.</param>
    /// <param name="source">Where it came from, to begin an error.</param>
    /// <exception cref="JsonException">It isn't a JSON object.</exception>
    /// <exception cref="ArgumentException">A setting isn't recognised or valid, or is given twice. The message has a line for each problem.</exception>
    public static Dictionary<string, string?> Read(string? json, string source)
    {
        var settings = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        if (string.IsNullOrWhiteSpace(json)) { return settings; }

        var problems = new List<string>();
        using var document = Parse(json, source);
        foreach (var (path, element) in ReadValues(document.RootElement, []))
        {
            var value = ToText(element);
            // NB. long names aren't checked until they're used. Others are ignored, such as $schema
            var problem = element.ValueKind == JsonValueKind.Array ? NotAValue(path) : path.Length > 1 ? FindProblem(path, value) : null;
            if (problem != null) { problems.Add(problem); }
            if (!settings.TryAdd(string.Join('_', path), value))
            {
                problems.Add($"{source} gives a setting more than once: {string.Join('.', path)}. Remove all but one.");
            }
        }
        // NB. each setting of an unknown network has the same problem
        return problems.Count == 0 ? settings : throw new ArgumentException(string.Join('\n', problems.Distinct()));
    }

    /// <summary>Reads one setting, written as a path and a value, eg. <c>$.NEWS.Mastodon.MaxLength: 500</c>. As in JSON, <c>null</c> clears it.</summary>
    /// <exception cref="ArgumentException">It isn't in that form, or the setting isn't recognised or valid.</exception>
    public static Dictionary<string, string?> ReadParameter(string parameter)
    {
        var parts = parameter.Split(':', 2, StringSplitOptions.TrimEntries);
        var name = parts[0].StartsWith("$.", StringComparison.Ordinal) ? parts[0][2..] : parts[0];
        // a long name has the same parts
        var path = !name.Contains('.') && SettingName.Parse(name) is { } found ? [found.Account, $"{found.Network}", found.Setting] : name.Split('.');
        var isAccounts = name.Equals(AccountSettings.AccountsName, StringComparison.OrdinalIgnoreCase);
        if (parts.Length < 2 || (path.Length != 3 && !isAccounts) || path.Any(string.IsNullOrWhiteSpace))
        {
            throw new ArgumentException("--json-parameter needs a path and a value, eg. '$.NEWS.Mastodon.MaxLength: 500'");
        }

        var value = parts[1] == "null" ? null : parts[1];
        if (!isAccounts && FindProblem(path, value) is { } problem) { throw new ArgumentException(problem); }
        return new() { [string.Join('_', path)] = value };
    }

    private static JsonDocument Parse(string json, string source)
    {
        try
        {
            var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Object
                ? document
                : throw new JsonException($"{source} isn't a JSON object, eg. {{ \"NEWS\": {{ \"Mastodon\": {{ \"MaxLength\": 500 }} }} }}");
        }
        catch (JsonException e) when (e.LineNumber != null)
        {
            // The original error can quote the JSON, which may hold credentials, so it's left out
            throw new JsonException($"{source} isn't valid JSON. Check line {e.LineNumber + 1}, near character {e.BytePositionInLine + 1}.");
        }
    }

    /// <summary>Finds each value, and the names that lead to it.</summary>
    private static IEnumerable<(string[] Path, JsonElement Value)> ReadValues(JsonElement element, string[] path)
        => element.ValueKind == JsonValueKind.Object
            ? element.EnumerateObject().SelectMany(property => ReadValues(property.Value, [.. path, property.Name.Trim()]))
            : [(path, element)];

    private static string? ToText(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Null => null,
        // true and false are written differently by C#
        JsonValueKind.True or JsonValueKind.False => value.GetRawText(),
        _ => value.ToString()
    };

    /// <summary>Describes what's wrong with a setting, or returns null if nothing is.</summary>
    private static string? FindProblem(string[] path, string? value)
    {
        var name = string.Join('.', path);
        var networks = Enum.GetValues<SocialNetwork>().Where(network => path[1].Equals($"{network}", StringComparison.OrdinalIgnoreCase)).ToList();
        if (networks.Count == 0)
        {
            return $"Network not recognised: {path[0]}.{path[1]}. Use one of: {string.Join(", ", Enum.GetNames<SocialNetwork>())}";
        }
        if (path.Length == 2) { return $"{name} should hold settings, eg. {{ \"MaxLength\": 300 }}"; }

        if (SettingTypes.Find(networks[0], path[2]) is not { } type) { return SettingTypes.NotRecognised($"{path[0]}.{path[1]}.{path[2]}", networks[0]); }
        if (path.Length > 3) { return NotAValue(path[..3]); }
        return type.FindProblem(networks[0], value) is { } problem ? $"{name} isn't valid. {problem}" : null;
    }

    private static string NotAValue(string[] path) => $"{string.Join('.', path)} should be text, a number, true or false.";
}
