using System.Text.Json;

namespace Presence.SocialFormat.Lib.IO;

/// <summary>Reads JSON, with errors that say where it came from.</summary>
internal static class InputReader
{
    public static T ReadInputFileJson<T>(string path)
    {
        if (!File.Exists(path))
        {
            throw new FileNotFoundException($"Input file not found: {path}", path);
        }

        return ParseJson<T>(File.ReadAllText(path), $"Input file {path}");
    }

    public static T ReadStdInJson<T>() => ParseJson<T>(Console.In.ReadToEnd(), "Standard input");

    /// <param name="input">The JSON to read.</param>
    /// <param name="source">Where the JSON came from, to begin an error message.</param>
    private static T ParseJson<T>(string input, string source)
    {
        if (string.IsNullOrWhiteSpace(input)) { throw new InvalidDataException($"{source} contains no data"); }
        try
        {
            return JsonSerializer.Deserialize<T>(input, JsonFormat.Options) ?? throw new InvalidDataException($"{source} contains no data");
        }
        catch (JsonException e)
        {
            throw new JsonException($"{source} isn't the JSON expected. {e.Message}", e);
        }
    }
}
