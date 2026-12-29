using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Connections.Slack;

/// <summary>
/// Stands for a post that was sent to Slack.
///
/// NB. Webhooks don't say what Slack calls the post, so this can't be used to find it.
/// </summary>
public class SlackWebhookPostReference : INetworkPostReference
{
    /// <summary>Creates a reference.</summary>
    /// <param name="ts">What Slack calls the post, if it's known.</param>
    /// <param name="origin">The post, as given to Presence.</param>
    /// <param name="notifications">Anything the caller should know about how the post was sent.</param>
    public SlackWebhookPostReference(string? ts, CommonPost? origin, IEnumerable<NetworkPostNotification>? notifications = null)
    {
        Origin = origin;
        Ts = ts;
        Notifications = notifications ?? new List<NetworkPostNotification>();
    }

    /// <summary>What Slack calls the post: the time it was sent. Null for posts sent through a webhook.</summary>
    public string? Ts { get; private set; }

    /// <inheritdoc/>
    public IDictionary<string, string?> NetworkReferences => new Dictionary<string, string?>()
    {
        { "ts", Ts }
    };

    /// <inheritdoc/>
    public SocialNetwork Network => SocialNetwork.SlackWebhook;

    /// <inheritdoc/>
    public CommonPost? Origin { get; private set; }

    /// <inheritdoc/>
    public string? Link => null;

    /// <inheritdoc/>
    public IEnumerable<NetworkPostNotification> Notifications { get; private set; }
}