using System.Text.RegularExpressions;
using Presence.SocialFormat.Lib.Helpers;
using Presence.SocialFormat.Lib.Post;

namespace Presence.SocialFormat.Lib.Networks.Discord;

/// <summary>
/// Writes posts in Discord's markdown, see <see href="https://support.discord.com/hc/en-us/articles/210298617"/>.
/// </summary>
public static partial class DiscordMarkdown
{
    /// <summary>The greatest length of the title of a thread in a forum.</summary>
    private const int MaxTitleLength = 100;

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

    /// <summary>The post's title, cut at a whole word if it's longer than Discord allows.</summary>
    /// <exception cref="ArgumentException">The post has no title.</exception>
    public static string ComposeTitle(CommonPost post)
    {
        post.Title.RequireText("The title of a post that starts a thread in a forum");
        return new SocialSnippet(post.Title.Trim()).Truncate(MaxTitleLength, DiscordThreadComposer.DiscordPostRenderRules).Text ?? string.Empty;
    }

    /// <summary>The length of one part of a post as it's sent, for <see cref="PostRenderRules.CountLength"/>.</summary>
    internal static int CountLength(SocialSnippet? snippet, string text) => Write(snippet, text).Length;

    /// <summary>Writes one part of the post; <paramref name="snippet"/> is null for the space joining two snippets.</summary>
    private static string Write(SocialSnippet? snippet, string text)
        => snippet?.SnippetType == SnippetType.Link ? WriteLink(text, snippet.Reference ?? string.Empty) : text;

    /// <summary>
    /// Writes a link, showing its text if Discord can.
    ///
    /// Discord makes a link of any address by itself, so an address needs nothing around it.
    /// </summary>
    private static string WriteLink(string text, string address)
    {
        if (text == address) { return address; }
        if (LinkableText().IsMatch(text)) { return $"[{text}]({EscapeUrl(address)})"; }
        return text.ToUri()?.UriIsHttp() == true ? address : $"{text} ({EscapeUrl(address)})";
    }

    /// <summary>
    /// Text that can be a link: it holds no web address, and any square brackets are in pairs. Discord shows the markdown of any other.
    ///
    /// NB. Escaping the brackets doesn't help, as Discord shows the backslashes.
    /// </summary>
    [GeneratedRegex(@"^(?!.*https?://)([^\[\]]|\[[^\[\]]*\])+$", RegexOptions.IgnoreCase | RegexOptions.Singleline)]
    private static partial Regex LinkableText();

    /// <summary>Percent-encodes whatever would end or break the link.</summary>
    private static string EscapeUrl(string url)
        => url.Replace(" ", "%20").Replace("(", "%28").Replace(")", "%29").Replace("<", "%3C").Replace(">", "%3E");
}
