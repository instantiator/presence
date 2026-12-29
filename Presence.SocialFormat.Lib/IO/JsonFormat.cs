using System.Text.Json;
using System.Text.Json.Serialization;

namespace Presence.SocialFormat.Lib.IO;

/// <summary>The JSON that the tools read and write.</summary>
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
