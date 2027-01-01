namespace Presence.Posting.Lib.Connections.Mastodon;

/// <summary>A post to create. NB. Without a visibility, Mastodon uses the account's own default.</summary>
internal sealed record MastodonPost(string Status, string? InReplyToId, IReadOnlyList<string>? MediaIds, string? Visibility);

/// <summary>What identifies a new post, and where to see it.</summary>
internal sealed record MastodonStatus(string Id, string? Url);

/// <summary>An uploaded image. It has no address until Mastodon has finished processing it.</summary>
internal sealed record MastodonMedia(string Id, string? Url);

/// <summary>Why Mastodon refused a request.</summary>
internal sealed record MastodonError(string? Error);
