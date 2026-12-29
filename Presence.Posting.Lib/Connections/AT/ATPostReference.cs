using System.Text.RegularExpressions;
using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Connections.AT;

/// <summary>Identifies a post on an AT network, such as Bluesky.</summary>
public partial class ATPostReference : INetworkPostReference
{
    /// <summary>
    /// Identifies a post.
    ///
    /// Create one yourself from a <c>uri</c> and <c>cid</c> you kept, to delete that post or, if it began a thread, to reply to it.
    /// </summary>
    /// <param name="uri">The post's AT URI: at://did/collection/rkey</param>
    /// <param name="cid">Identifies this exact version of the post.</param>
    /// <param name="server">The server the post was sent to.</param>
    /// <param name="handle">The handle of the post's author.</param>
    /// <param name="origin">The post, as given to Presence.</param>
    /// <param name="notifications">Anything the caller should know about how the post was sent.</param>
    /// <exception cref="ArgumentException">The uri or cid isn't valid.</exception>
    public ATPostReference(string uri, string cid, string server, string handle, CommonPost? origin = null, IEnumerable<NetworkPostNotification>? notifications = null)
    {
        var parts = PostUriRegex().Match(uri);
        if (!parts.Success) { throw new ArgumentException($"Not a post's AT URI: {uri}", nameof(uri)); }
        Uri = uri;
        Did = parts.Groups["did"].Value;
        RKey = parts.Groups["rkey"].Value;
        Cid = string.IsNullOrWhiteSpace(cid) ? throw new ArgumentException("Post reference did not contain a Cid", nameof(cid)) : cid;
        Server = server;
        Handle = handle;
        Origin = origin;
        Notifications = notifications ?? new List<NetworkPostNotification>();
    }

    [GeneratedRegex(@"^at://(?<did>did:[^/\s]+)/[^/\s]+/(?<rkey>[^/\s]+)\z")]
    private static partial Regex PostUriRegex();

    /// <summary>Where the post was sent, eg. <c>bsky.social</c>.</summary>
    public string Server { get; }

    /// <summary>The handle of the post's author, eg. <c>someone.bsky.social</c>.</summary>
    public string Handle { get; }

    /// <summary>The post's AT URI: at://did/collection/rkey</summary>
    public string Uri { get; }

    /// <summary>Identifies the post's author, even if their handle changes.</summary>
    public string Did { get; }

    /// <summary>Identifies this exact version of the post.</summary>
    public string Cid { get; }

    /// <summary>Identifies the post among those by the same author. It's the last part of the <see cref="Uri"/>.</summary>
    public string RKey { get; }

    /// <summary>The first post of the thread this post replies to, or null if this post isn't a reply.</summary>
    internal AtRecordRef? Root { get; init; }

    /// <inheritdoc/>
    public CommonPost? Origin { get; private set; }

    /// <inheritdoc/>
    public IDictionary<string, string?> NetworkReferences => new Dictionary<string, string?>
    {
        { "uri", Uri },
        { "did", Did },
        { "cid", Cid },
        { "rkey", RKey },
        { "link", Link }
    };

    /// <inheritdoc/>
    public SocialNetwork Network => SocialNetwork.AT;

    /// <summary>The post's address on Bluesky's website, which shows posts from every AT server.</summary>
    public string? Link => $"https://bsky.app/profile/{Handle}/post/{RKey}";

    /// <inheritdoc/>
    public IEnumerable<NetworkPostNotification> Notifications { get; private set; }
}