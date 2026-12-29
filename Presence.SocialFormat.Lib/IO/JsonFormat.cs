using System.Text.Json;
using System.Text.Json.Serialization;

namespace Presence.SocialFormat.Lib.IO;

/// <summary>Shared by everything that reads or writes requests and threads, so that one tool understands another.</summary>
internal static class JsonFormat
{
    /// <summary>
    /// Writes indented camel case. Reads names in any case, but refuses those it doesn't know, as they are probably mistakes.
    /// </summary>
    public static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        WriteIndented = true
    };
}
