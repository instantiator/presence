using Presence.SocialFormat.Lib.DTO;

namespace Presence.SocialFormat.Lib.IO.Text;

/// <summary>Writes composed threads as a plain text summary, for a person to check.</summary>
public class HumanReadableWriter : IFormatWriter
{
    /// <inheritdoc/>
    public string ToString(ThreadCompositionResponse response)
    {
        var separator = "---";
        var lines = new List<string>();

        foreach (var (network, thread) in response.Threads)
        {
            lines.Add($"Network: {network} {(thread.Success ? "✅" : "❌")}");
            lines.Add(separator);
            lines.Add(string.Join($"\n   {separator}\n", thread.Posts.Select(p => " ⏩ " + p.ComposeText())));
            if (thread.ExceptionType != null)
            {
                lines.Add($"   {separator}");
                lines.Add($" ❌ {thread.ExceptionType}: {thread.ExceptionMessage}");
            }
            lines.Add(""); // break
        }
        return string.Join("\n", lines);
    }
}