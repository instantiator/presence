using Presence.SocialFormat.Lib.DTO;

namespace Presence.SocialFormat.Lib.IO.Text;

/// <summary>Writes composed threads as markdown, with a heading for each network and a table for each post's images.</summary>
public class MarkdownFormatWriter : IFormatWriter
{
    /// <inheritdoc/>
    public string ToString(ThreadCompositionResponse response)
    {
        var lines = new List<string>();
        foreach (var (name, thread) in response.ListThreads())
        {
            lines.Add($"## {name}");
            lines.Add(string.Empty);

            foreach (var post in thread.Posts)
            {
                lines.Add($"{post.ComposeText()}");
                lines.Add(string.Empty);

                if (post.Images.Count > 0)
                {
                    lines.Add("| " + string.Join(" | ", new string[post.Images.Count].Select((_, i) => $"Image {i + 1}")) + " |");
                    lines.Add("|" + string.Join("|", new string[post.Images.Count].Select((_, i) => $"-")) + "|");
                    lines.Add("|" + string.Join(" | ", post.Images.Select(img => $"![{img.AltText}]({img.SourceUrl})")) + " |");
                    lines.Add(string.Empty);
                }
            }

            if (thread.ExceptionType != null)
            {
                lines.Add($"❌ {thread.ExceptionType}: {thread.ExceptionMessage}");
                lines.Add(string.Empty);
            }
        }

        return string.Join("\n", lines);
    }
}