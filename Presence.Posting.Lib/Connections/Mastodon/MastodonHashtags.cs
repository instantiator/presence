using System.Text.RegularExpressions;
using Presence.SocialFormat.Lib.Constants;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Connections.Mastodon;

/// <summary>Finds hashtags that Mastodon won't link as they were written.</summary>
internal static partial class MastodonHashtags
{
    /// <summary>
    /// The part of a hashtag that Mastodon links. It can't be only numbers, unless something such as <c>_</c> joins them.
    /// See: https://github.com/mastodon/mastodon/blob/main/app/models/tag.rb
    /// </summary>
    [GeneratedRegex(@"^#([\w\p{M}][\w\p{M}·・\u200c]*[\p{L}_·・\u200c][\w\p{M}·・\u200c]*[\w\p{M}]|[\w\p{M}]*\p{L}[\w\p{M}]*)")]
    private static partial Regex LinkedHashtag();

    /// <returns>A warning for each hashtag that Mastodon cuts short, or doesn't link.</returns>
    public static List<NetworkPostNotification> FindProblems(CommonPost post)
        => post.Compose()
            .Where(part => part.Snippet?.SnippetType == SnippetType.Tag && !string.IsNullOrWhiteSpace(part.Text))
            .Select(part => part.Text.TrimEnd())
            .Select(tag => (Tag: tag, Linked: LinkedHashtag().Match(tag).Value))
            .Where(hashtag => hashtag.Linked != hashtag.Tag)
            .Select(hashtag => Warn(hashtag.Tag, hashtag.Linked))
            .ToList();

    private static NetworkPostNotification Warn(string tag, string linked) => new()
    {
        Message = linked.Length > 0
            ? $"Mastodon cuts the hashtag {tag} short: it links {linked}, and shows the rest as text. To keep it whole, use only letters, numbers and _."
            : $"Mastodon shows {tag} as text, not as a hashtag. To make it one, start with a letter, and use only letters, numbers and _.",
        NotificationType = NetworkPostNotificationType.Hashtag,
        Severity = NetworkPostNotificationSeverity.Warning
    };
}
