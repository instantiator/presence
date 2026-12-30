using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Connections.Slack;

/// <summary>Identifies a message that a Slack app sent.</summary>
public class SlackPostReference : INetworkPostReference
{
    /// <summary>
    /// Identifies a message.
    ///
    /// Create one yourself from the values you kept, to delete that message or reply to it.
    /// </summary>
    /// <param name="channel">The ID of the message's channel. Its name won't do.</param>
    /// <param name="ts">What Slack calls the message: the time it was sent.</param>
    /// <param name="threadTs">The first message of its thread, if this one is a reply.</param>
    /// <param name="origin">The post, as given to Presence.</param>
    /// <param name="notifications">Anything the caller should know about how the post was sent.</param>
    /// <param name="link">The message's address, for people who can see the channel.</param>
    /// <param name="files">The IDs of its images, separated by commas. Without them, deleting the message leaves its images in Slack's storage.</param>
    public SlackPostReference(string channel, string ts, string? threadTs = null, CommonPost? origin = null, IEnumerable<NetworkPostNotification>? notifications = null, string? link = null, string? files = null)
    {
        Channel = channel;
        Ts = ts;
        ThreadTs = threadTs;
        Origin = origin;
        Notifications = notifications ?? [];
        Link = link;
        Files = files;
    }

    /// <summary>The ID of the message's channel.</summary>
    public string Channel { get; }

    /// <summary>What Slack calls the message: the time it was sent. It's only unique within the channel.</summary>
    public string Ts { get; }

    /// <summary>The first message of the thread, or null if this isn't a reply.</summary>
    public string? ThreadTs { get; }

    /// <summary>The IDs of the message's images in Slack's storage, separated by commas. Null if there are none.</summary>
    public string? Files { get; }

    /// <summary>Each of the <see cref="Files"/>.</summary>
    internal string[] FileIds => Files?.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) ?? [];

    /// <inheritdoc/>
    public CommonPost? Origin { get; }

    /// <inheritdoc/>
    public IDictionary<string, string?> NetworkReferences => new Dictionary<string, string?>
    {
        { "channel", Channel },
        { "ts", Ts },
        { "thread_ts", ThreadTs },
        { "link", Link },
        { "files", Files }
    };

    /// <inheritdoc/>
    public SocialNetwork Network => SocialNetwork.Slack;

    /// <summary>The web address of the message. Null if Slack didn't give one, which doesn't mean that the message wasn't sent.</summary>
    public string? Link { get; }

    /// <inheritdoc/>
    public IEnumerable<NetworkPostNotification> Notifications { get; }
}
