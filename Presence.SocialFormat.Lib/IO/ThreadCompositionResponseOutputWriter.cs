using System.Text.Json;
using Presence.SocialFormat.Lib.Constants;
using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.IO.Text;

namespace Presence.SocialFormat.Lib.IO;

/// <summary>Writes composed threads as text.</summary>
public class ThreadCompositionResponseOutputWriter
{
    /// <summary>Writes the thread for each network. Use <see cref="OutputFormat.JSON"/> if they will be read back.</summary>
    public static string Encode(OutputFormat format, ThreadCompositionResponse response)
    {
        return format switch
        {
            OutputFormat.JSON => JsonSerializer.Serialize(response, JsonFormat.Options),
            OutputFormat.HR => new HumanReadableWriter().ToString(response),
            OutputFormat.MD => new MarkdownFormatWriter().ToString(response),
            _ => throw new ArgumentOutOfRangeException(nameof(format), format, "Unknown output format.")
        };
    }
}
