using Presence.SocialFormat.Lib.Helpers;
using Presence.SocialFormat.Lib.Post;

namespace Presence.SocialFormat.Lib.Networks.Slack;

/// <summary>
/// Writes posts in Slack's mrkdwn, see <see href="https://docs.slack.dev/messaging/formatting-message-text"/>.
/// </summary>
public static class SlackMrkdwn
{
    /// <summary>The post's text, with its links kept. Formatting such as <c>*bold*</c> is left for Slack to apply.</summary>
    /// <exception cref="ArgumentException">A link has no text or address.</exception>
    public static string Compose(CommonPost post)
    {
        var parts = post.Compose().ToList();
        foreach (var (link, text) in parts.Where(part => part.Snippet?.SnippetType == SnippetType.Link))
        {
            link!.Reference.RequireText("Link reference");
            text.RequireText("Link text");
        }
        return string.Concat(parts.Select(part => Write(part.Snippet, part.Text)));
    }

    /// <summary>The length of one part of a post as it's sent, for <see cref="PostRenderRules.CountLength"/>.</summary>
    internal static int CountLength(SocialSnippet? snippet, string text) => Write(snippet, text).Length;

    /// <summary>Writes one part of the post; <paramref name="snippet"/> is null for the space joining two snippets.</summary>
    private static string Write(SocialSnippet? snippet, string text)
        => snippet?.SnippetType == SnippetType.Link ? $"<{EscapeUrl(snippet.Reference ?? string.Empty)}|{Escape(text)}>" : Escape(text);

    /// <summary>Escapes Slack's three control characters.</summary>
    private static string Escape(string text)
        => text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    /// <summary>Percent-encodes whatever would end or break the link, then escapes the rest.</summary>
    private static string EscapeUrl(string url)
        => Escape(url.Replace(" ", "%20").Replace("<", "%3C").Replace(">", "%3E").Replace("|", "%7C"));
}
