using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Networks;

namespace Presence.Posting.Lib.Connections.Slack;

/// <summary>How to post through a Slack app: its token, and the channel to post in.</summary>
public class SlackAccount : AbstractNetworkAccount
{
    /// <summary>Creates an account.</summary>
    /// <param name="prefix">Your own name for the account, eg. <c>TEST2</c>.</param>
    /// <param name="credentials">The app's bot token, and the channel.</param>
    /// <exception cref="ArgumentException">There is a credential that the network doesn't use.</exception>
    public SlackAccount(string prefix, IDictionary<NetworkCredentialType, string?> credentials) : base(prefix, credentials)
    {
    }

    /// <inheritdoc/>
    public override IEnumerable<NetworkCredentialType> AcceptedCredentials => RequiredCredentials;

    /// <inheritdoc/>
    public override IEnumerable<NetworkCredentialType> RequiredCredentials =>
    [
        NetworkCredentialType.BotToken,
        NetworkCredentialType.Channel
    ];

    /// <inheritdoc/>
    public override SocialNetwork SocialNetwork => SocialNetwork.Slack;
}
