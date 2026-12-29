using System.Text.Json;
using Presence.SocialFormat.Lib.Constants;
using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.IO.Text;

namespace Presence.SocialFormat.Lib.IO;

public class ThreadCompositionResponseOutputWriter
{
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
