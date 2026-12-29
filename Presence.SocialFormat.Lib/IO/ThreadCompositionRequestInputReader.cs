using Presence.SocialFormat.Lib.Constants;
using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.IO.Text;

namespace Presence.SocialFormat.Lib.IO;

/// <summary>Reads a request for a thread from a file, or from standard input.</summary>
public class ThreadCompositionRequestInputReader
{
    /// <summary>Works out the format of a file from the end of its name.</summary>
    /// <param name="path">The name of the file, which doesn't need to exist.</param>
    /// <returns>The format, or null if <paramref name="path"/> is null.</returns>
    /// <exception cref="NotSupportedException">The name doesn't end with <c>.md</c> or <c>.json</c>.</exception>
    public static ThreadCompositionRequestInputFormat? DetectFormat(string? path)
    {
        var ext = path?.Split('.').LastOrDefault()?.Trim().ToLowerInvariant();
        return ext switch
        {
            null => null,
            "json" => ThreadCompositionRequestInputFormat.JSON,
            "md" => ThreadCompositionRequestInputFormat.MD,
            _ => throw new NotSupportedException($"Input format not recognised: {ext}. Use a .md or .json file, or specify the format.")
        };
    }

    /// <summary>Reads a request.</summary>
    /// <param name="format">The format it's written in.</param>
    /// <param name="path">The file to read, or null or blank for standard input.</param>
    /// <exception cref="FileNotFoundException">The file doesn't exist.</exception>
    /// <exception cref="InvalidDataException">JSON was expected, but there was no data.</exception>
    /// <exception cref="System.Text.Json.JsonException">The JSON isn't valid, or has properties that a request doesn't.</exception>
    public static ThreadCompositionRequest Decode(ThreadCompositionRequestInputFormat format, string? path)
    {
        return string.IsNullOrWhiteSpace(path)
            ? DecodeStdIn(format)
            : DecodeInputFile(format, path);
    }

    private static ThreadCompositionRequest DecodeInputFile(ThreadCompositionRequestInputFormat format, string path)
    {
        return format switch
        {
            ThreadCompositionRequestInputFormat.JSON => InputReader.ReadInputFileJson<ThreadCompositionRequest>(path),
            ThreadCompositionRequestInputFormat.MD => new MarkdownFormatParser().ToRequest(File.ReadAllText(path)),
            _ => throw new NotSupportedException($"Input format not supported: {format}")
        };
    }

    private static ThreadCompositionRequest DecodeStdIn(ThreadCompositionRequestInputFormat format)
    {
        return format switch
        {
            ThreadCompositionRequestInputFormat.JSON => InputReader.ReadStdInJson<ThreadCompositionRequest>(),
            ThreadCompositionRequestInputFormat.MD => new MarkdownFormatParser().ToRequest(Console.In.ReadToEnd()),
            _ => throw new NotSupportedException($"Input format not supported: {format}")
        };
    }
}
