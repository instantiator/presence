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
        => string.Concat(post.Compose().Select(part => Write(part.Snippet, part.Text)));

    /// <summary>Writes one part of the post; <paramref name="snippet"/> is null for the space joining two snippets.</summary>
    private static string Write(SocialSnippet? snippet, string text)
        => snippet?.SnippetType == SnippetType.Link ? WriteLink(snippet.Reference, text) : Escape(text);

    private static string WriteLink(string? url, string text)
    {
        url.RequireText("Link reference");
        text.RequireText("Link text");
        return $"<{EscapeUrl(url)}|{Escape(text)}>";
    }

    /// <summary>Escapes Slack's three control characters.</summary>
    private static string Escape(string text)
        => text.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");

    /// <summary>Percent-encodes whatever would end or break the link, then escapes the rest.</summary>
    private static string EscapeUrl(string url)
        => Escape(url.Replace(" ", "%20").Replace("<", "%3C").Replace(">", "%3E").Replace("|", "%7C"));
}
