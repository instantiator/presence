using System.Text.Json;

namespace Presence.Posting.Lib.Config;

internal static class JsonConfigReader
{
    /// <summary>
    /// Reads settings from a JSON object that has a text value for each key.
    /// </summary>
    /// <returns>The settings, or null if there are none.</returns>
    /// <exception cref="JsonException">The JSON isn't valid.</exception>
    public static IDictionary<string, string?>? ReadJsonConfig(string? json)
    {
        if (string.IsNullOrWhiteSpace(json)) { return null; }
        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, string?>>(json);
        }
        catch (JsonException e)
        {
            // The original error can quote the JSON, which holds credentials, so it's left out
            throw new JsonException($"The JSON configuration must be an object with a text value for each key. Check line {e.LineNumber + 1}, near character {e.BytePositionInLine + 1}.");
        }
    }
}
