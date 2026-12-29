using System.Diagnostics.CodeAnalysis;
using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Networks;

namespace Presence.Posting.Lib.Connections;

/// <summary>
/// An account on a social network: a prefix to tell it apart from others, and its credentials.
///
/// To support a network, extend <see cref="AbstractNetworkAccount"/>.
/// </summary>
[SuppressMessage("Naming", "CA1710", Justification = "An account is a set of credentials; a Dictionary/Collection suffix would obscure the domain concept.")]
public interface INetworkAccount : IDictionary<NetworkCredentialType, string?>
{
    /// <summary>Where the account is, eg. <see cref="SocialNetwork.AT"/> for Bluesky.</summary>
    public SocialNetwork SocialNetwork { get; }

    /// <summary>Your own name for the account, which begins the name of each of its settings, eg. <c>TEST1</c>.</summary>
    public string AccountPrefix { get; }

    /// <summary>Checks that the account has every credential it needs, and no others. This doesn't try to connect.</summary>
    /// <returns>Whether the account is valid, and a message about each problem. Messages never include the credentials.</returns>
    public (bool Valid, IEnumerable<string> Errors) Validate();
}