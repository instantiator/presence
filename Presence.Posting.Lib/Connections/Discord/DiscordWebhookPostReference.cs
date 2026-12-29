using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Connections.Discord;

/// <summary>Identifies a message that was sent through a Discord webhook.</summary>
public class DiscordWebhookPostReference : INetworkPostReference
{
    /// <summary>
    /// Identifies a message.
    ///
    /// Create one yourself from an <c>id</c> you kept, to delete that message.
    /// </summary>
    /// <param name="id">Discord's id for the message.</param>
    /// <param name="link">The message's address, for people who can see the channel.</param>
    /// <param name="origin">The post, as given to Presence.</param>
    /// <param name="notifications">Anything the caller should know about how the post was sent.</param>
    public DiscordWebhookPostReference(string id, string? link = null, CommonPost? origin = null, IEnumerable<NetworkPostNotification>? notifications = null)
    {
        Id = id;
        Link = link;
        Origin = origin;
        Notifications = notifications ?? [];
    }

    /// <summary>Discord's id for the message.</summary>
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
    public SocialNetwork Network => SocialNetwork.DiscordWebhook;

    /// <inheritdoc/>
    public IEnumerable<NetworkPostNotification> Notifications { get; }
}
