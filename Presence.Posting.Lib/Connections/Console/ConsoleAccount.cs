using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Networks;

namespace Presence.Posting.Lib.Connections.Console;

/// <summary>Stands for an account, when printing posts to the console.</summary>
public class ConsoleAccount : AbstractNetworkAccount
{
    /// <summary>Creates an account.</summary>
    /// <param name="accountPrefix">Your own name for the account, eg. <c>TEST1</c>.</param>
    /// <param name="credentials">The text to print before each post.</param>
    /// <exception cref="ArgumentException">There is a credential that the network doesn't use.</exception>
    public ConsoleAccount(string accountPrefix, IDictionary<NetworkCredentialType, string?>? credentials = null) : base(accountPrefix, credentials)
    {
    }

    /// <inheritdoc/>
    public override SocialNetwork SocialNetwork => SocialNetwork.Console;

    /// <inheritdoc/>
    public override IEnumerable<NetworkCredentialType> AcceptedCredentials => [NetworkCredentialType.PrintPrefix];

    /// <inheritdoc/>
    public override IEnumerable<NetworkCredentialType> RequiredCredentials => [NetworkCredentialType.PrintPrefix];
}