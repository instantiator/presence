using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Networks;

namespace Presence.Posting.Lib.Connections.Discord;

/// <summary>How to reach a Discord channel: the address of a webhook that belongs to it.</summary>
public class DiscordWebhookAccount : AbstractNetworkAccount
{
    /// <summary>Creates an account.</summary>
    /// <param name="prefix">Your own name for the account, eg. <c>TEST4</c>.</param>
    /// <param name="credentials">The address of the webhook, and optionally whether it belongs to a forum.</param>
    /// <exception cref="ArgumentException">There is a credential that the network doesn't use.</exception>
    public DiscordWebhookAccount(string prefix, IDictionary<NetworkCredentialType, string?> credentials) : base(prefix, credentials)
    {
    }

    /// <inheritdoc/>
    public override IEnumerable<NetworkCredentialType> AcceptedCredentials => [.. RequiredCredentials, NetworkCredentialType.Forum];

    /// <inheritdoc/>
    public override IEnumerable<NetworkCredentialType> RequiredCredentials => [NetworkCredentialType.IncomingWebhookUrl];

    /// <inheritdoc/>
    public override SocialNetwork SocialNetwork => SocialNetwork.DiscordWebhook;
}
