using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Networks;

namespace Presence.Posting.Lib.Connections.Slack;

/// <summary>A Slack channel, through an incoming webhook.</summary>
public class SlackWebhookAccount : AbstractNetworkAccount
{
    /// <summary>Creates an account.</summary>
    /// <param name="accountPrefix">Your own name for the account, eg. <c>TEST1</c>.</param>
    /// <param name="credentials">The address of the webhook.</param>
    /// <exception cref="ArgumentException">There is a credential that the network doesn't use.</exception>
    public SlackWebhookAccount(string accountPrefix, IDictionary<NetworkCredentialType, string?>? credentials = null) : base(accountPrefix, credentials)
    {
    }

    /// <inheritdoc/>
    public override SocialNetwork SocialNetwork => SocialNetwork.SlackWebhook;

    /// <inheritdoc/>
    public override IEnumerable<NetworkCredentialType> AcceptedCredentials =>
    [
        NetworkCredentialType.IncomingWebhookUrl,

    ];

    /// <inheritdoc/>
    public override IEnumerable<NetworkCredentialType> RequiredCredentials =>
    [
        NetworkCredentialType.IncomingWebhookUrl,
    ];
}