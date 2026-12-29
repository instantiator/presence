using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Connections.Mastodon;

/// <summary>Identifies a post on a Mastodon server.</summary>
public class MastodonPostReference : INetworkPostReference
{
    /// <summary>
    /// Identifies a post.
    ///
    /// Create one yourself from an <c>id</c> you kept, to delete that post or reply to it.
    /// </summary>
    /// <param name="id">Identifies the post on the account's server.</param>
    /// <param name="link">The post's address.</param>
    /// <param name="origin">The post, as given to Presence.</param>
    /// <param name="notifications">Anything the caller should know about how the post was sent.</param>
    public MastodonPostReference(string id, string? link = null, CommonPost? origin = null, IEnumerable<NetworkPostNotification>? notifications = null)
    {
        Id = id;
        Link = link;
        Origin = origin;
        Notifications = notifications ?? [];
    }

    /// <summary>Identifies the post on the account's server. Other servers know it by another id.</summary>
    public string Id { get; }

    /// <inheritdoc/>
    public string? Link { get; }

    /// <inheritdoc/>
    public CommonPost? Origin { get; }

    /// <inheritdoc/>
    public IDictionary<string, string?> NetworkReferences => new Dictionary<string, string?>
    {
        { "id", Id },
        { "link", Link }
    };

    /// <inheritdoc/>
    public SocialNetwork Network => SocialNetwork.Mastodon;

    /// <inheritdoc/>
    public IEnumerable<NetworkPostNotification> Notifications { get; }
}
