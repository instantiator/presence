using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Connections.Console;

/// <summary>Identifies a post that was printed to the console.</summary>
public class ConsolePostReference : INetworkPostReference
{
    /// <summary>A <c>guid</c>, which is printed with the post.</summary>
    public IDictionary<string, string?> NetworkReferences { get; init; } = new Dictionary<string, string?>()
    {
        { "guid", Guid.NewGuid().ToString() }
    };

    /// <inheritdoc/>
    public SocialNetwork Network => SocialNetwork.Console;

    /// <inheritdoc/>
    public CommonPost? Origin { get; init; }

    /// <summary>Always the same text, as there is nothing to link to.</summary>
    public string? Link => "(printed to console)";

    /// <inheritdoc/>
    public IEnumerable<NetworkPostNotification> Notifications { get; private set; } = new List<NetworkPostNotification>();
}