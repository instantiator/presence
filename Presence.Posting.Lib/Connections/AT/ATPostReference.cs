using System.Text.RegularExpressions;
using Presence.Posting.Lib.Connections.AT;
using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Connections;

/// <summary>Identifies a post on an AT network, such as Bluesky.</summary>
public partial class ATPostReference : INetworkPostReference
{
    /// <param name="uri">The post's AT URI: at://did/collection/rkey</param>
    /// <param name="cid">Identifies this exact version of the post.</param>
    /// <param name="server">The server the post was sent to.</param>
    /// <param name="handle">The handle of the post's author.</param>
    /// <param name="origin">The post, as given to Presence.</param>
    /// <param name="notifications">Anything the caller should know about how the post was sent.</param>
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

    public string Server { get; }
    public string Handle { get; }
    public string Uri { get; }
    public string Did { get; }
    public string Cid { get; }
    public string RKey { get; }

    /// <summary>The first post of the thread this post replies to, or null if this post isn't a reply.</summary>
    internal AtRecordRef? Root { get; init; }
    public CommonPost? Origin { get; private set; }
    public IDictionary<string, string?> NetworkReferences => new Dictionary<string, string?>
    {
        { "uri", Uri },
        { "did", Did },
        { "cid", Cid },
        { "rkey", RKey },
        { "link", Link }
    };

    public SocialNetwork Network => SocialNetwork.AT;

    public string? Link => $"https://bsky.app/profile/{Handle}/post/{RKey}";

    public IEnumerable<NetworkPostNotification> Notifications { get; private set; }
}