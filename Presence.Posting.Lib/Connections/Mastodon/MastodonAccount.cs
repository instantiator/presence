using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Networks;

namespace Presence.Posting.Lib.Connections.Mastodon;

/// <summary>How to sign in to Mastodon: the server that hosts the account, and a token.</summary>
public class MastodonAccount : AbstractNetworkAccount
{
    /// <summary>Creates an account.</summary>
    /// <param name="prefix">Your own name for the account, eg. <c>TEST3</c>.</param>
    /// <param name="credentials">The server, and an access token from the account's settings on it.</param>
    /// <exception cref="ArgumentException">There is a credential that the network doesn't use.</exception>
    public MastodonAccount(string prefix, IDictionary<NetworkCredentialType, string?> credentials) : base(prefix, credentials)
    {
    }

    /// <inheritdoc/>
    public override IEnumerable<NetworkCredentialType> AcceptedCredentials => RequiredCredentials;

    /// <inheritdoc/>
    public override IEnumerable<NetworkCredentialType> RequiredCredentials =>
    [
        NetworkCredentialType.Server,
        NetworkCredentialType.AccessToken
    ];

    /// <inheritdoc/>
    public override SocialNetwork SocialNetwork => SocialNetwork.Mastodon;
}
