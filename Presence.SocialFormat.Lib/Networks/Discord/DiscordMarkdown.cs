using System.Text.RegularExpressions;
using Presence.SocialFormat.Lib.Helpers;
using Presence.SocialFormat.Lib.Post;

namespace Presence.SocialFormat.Lib.Networks.Discord;

/// <summary>
/// Writes posts in Discord's markdown, see <see href="https://support.discord.com/hc/en-us/articles/210298617"/>.
/// </summary>
public static partial class DiscordMarkdown
{
    /// <summary>The post's text, with its links kept. Formatting such as <c>**bold**</c> is left for Discord to apply.</summary>
    /// <exception cref="ArgumentException">A link has no text or address.</exception>
    public static string Compose(CommonPost post)
    {
        var parts = post.Compose().ToList();
        foreach (var (link, text) in parts.Where(part => part.Snippet?.SnippetType == SnippetType.Link))
        {
            link?.Reference.RequireText("Link reference");
            text.RequireText("Link text");
        }
        return string.Concat(parts.Select(part => Write(part.Snippet, part.Text)));
    }

    /// <summary>The length of one part of a post as it's sent, for <see cref="PostRenderRules.CountLength"/>.</summary>
    internal static int CountLength(SocialSnippet? snippet, string text) => Write(snippet, text).Length;

    /// <summary>
    /// Writes one part of the post; <paramref name="snippet"/> is null for the space joining two snippets.
    ///
    /// Discord makes a link of an address by itself, so that is left as it is.
    /// </summary>
    private static string Write(SocialSnippet? snippet, string text)
        => snippet?.SnippetType == SnippetType.Link && text != snippet.Reference
            ? $"[{LinkControls().Replace(text, @"\$0")}]({EscapeUrl(snippet.Reference ?? string.Empty)})"
            : text;

    /// <summary>What would end a link's text early.</summary>
    [GeneratedRegex(@"[\\\[\]]")]
    private static partial Regex LinkControls();

    /// <summary>Percent-encodes whatever would end or break the link.</summary>
    private static string EscapeUrl(string url)
        => url.Replace(" ", "%20").Replace("(", "%28").Replace(")", "%29").Replace("<", "%3C").Replace(">", "%3E");
}
