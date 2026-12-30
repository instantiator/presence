using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Connections.Discord;

/// <summary>Identifies a message that was sent through a Discord webhook.</summary>
public class DiscordWebhookPostReference : INetworkPostReference
{
    /// <summary>
    /// Identifies a message.
    ///
    /// Create one yourself from an <c>id</c> and <c>thread_id</c> you kept, to delete that message.
    /// </summary>
    /// <param name="id">Discord's id for the message.</param>
    /// <param name="link">The message's address, for people who can see the channel.</param>
    /// <param name="origin">The post, as given to Presence.</param>
    /// <param name="notifications">Anything the caller should know about how the post was sent.</param>
    /// <param name="threadId">Discord's id for the forum post that the message is in. Leave out if it isn't in a forum.</param>
    public DiscordWebhookPostReference(string id, string? link = null, CommonPost? origin = null, IEnumerable<NetworkPostNotification>? notifications = null, string? threadId = null)
    {
        Id = id;
        Link = link;
        Origin = origin;
        Notifications = notifications ?? [];
        ThreadId = threadId;
    }

    /// <summary>Discord's id for the message.</summary>
    public string Id { get; }

    /// <summary>Discord's id for the forum post that the message is in. Null if it isn't in a forum.</summary>
    public string? ThreadId { get; }

    /// <inheritdoc/>
    public string? Link { get; }

    /// <inheritdoc/>
    public CommonPost? Origin { get; }

    /// <inheritdoc/>
    public IDictionary<string, string?> NetworkReferences => new Dictionary<string, string?>
    {
        { "id", Id },
        { "thread_id", ThreadId },
        { "link", Link }
    };

    /// <inheritdoc/>
    public SocialNetwork Network => SocialNetwork.DiscordWebhook;

    /// <inheritdoc/>
    public IEnumerable<NetworkPostNotification> Notifications { get; }
}
