using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Networks;

namespace Presence.Posting.Lib.Connections.AT;

/// <summary>An account on an AT Protocol network, such as Bluesky.</summary>
public class ATAccount : AbstractNetworkAccount
{
    /// <summary>Creates an account.</summary>
    /// <param name="prefix">Your own name for the account, eg. <c>TEST1</c>.</param>
    /// <param name="credentials">The account name and app password, and the server if it isn't Bluesky's.</param>
    /// <exception cref="ArgumentException">There is a credential that the network doesn't use.</exception>
    public ATAccount(string prefix, IDictionary<NetworkCredentialType, string?> credentials) : base(prefix, credentials)
    {
    }

    /// <inheritdoc/>
    public override IEnumerable<NetworkCredentialType> AcceptedCredentials =>
    [
        NetworkCredentialType.AccountName,
        NetworkCredentialType.AppPassword,
        NetworkCredentialType.Server
    ];

    /// <inheritdoc/>
    public override IEnumerable<NetworkCredentialType> RequiredCredentials =>
    [
        NetworkCredentialType.AccountName,
        NetworkCredentialType.AppPassword
    ];

    /// <inheritdoc/>
    public override SocialNetwork SocialNetwork => SocialNetwork.AT;
}