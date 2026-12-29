using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Connections;

/// <summary>Identifies a post that was sent to a social network, so that you can link to it, reply to it, or delete it.</summary>
public interface INetworkPostReference
{
    /// <summary>What the network calls the post. The names depend on the network, eg. <c>uri</c> and <c>cid</c> for AT.</summary>
    public IDictionary<string, string?> NetworkReferences { get; }

    /// <summary>Where the post is, eg. <see cref="SocialNetwork.AT"/> for Bluesky.</summary>
    public SocialNetwork Network { get; }

    /// <summary>The post, as given to Presence. Null if it isn't known.</summary>
    public CommonPost? Origin { get; }

    /// <summary>The web address of the post. Null if the network doesn't give one, as with a Slack webhook.</summary>
    public string? Link { get; }

    /// <summary>Anything you should know about how the post was sent. Usually empty.</summary>
    public IEnumerable<NetworkPostNotification> Notifications { get; }
}