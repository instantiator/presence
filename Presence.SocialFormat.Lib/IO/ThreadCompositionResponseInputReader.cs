using Presence.SocialFormat.Lib.DTO;

namespace Presence.SocialFormat.Lib.IO;

/// <summary>
/// Reads composed threads from a file, or from standard input.
///
/// They must be the JSON that <see cref="ThreadCompositionResponseOutputWriter"/> writes, from the same version of this library.
/// </summary>
public class ThreadCompositionResponseInputReader
{
    /// <summary>Reads composed threads.</summary>
    /// <param name="path">The file to read, or null or blank for standard input.</param>
    /// <exception cref="FileNotFoundException">The file doesn't exist.</exception>
    /// <exception cref="InvalidDataException">There was no data.</exception>
    /// <exception cref="System.Text.Json.JsonException">The JSON isn't valid, or isn't composed threads.</exception>
    public static ThreadCompositionResponse Decode(string? path)
    {
        return string.IsNullOrWhiteSpace(path)
            ? InputReader.ReadStdInJson<ThreadCompositionResponse>()
            : InputReader.ReadInputFileJson<ThreadCompositionResponse>(path);
    }
}
