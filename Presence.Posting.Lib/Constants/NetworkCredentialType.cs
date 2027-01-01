namespace Presence.Posting.Lib.Constants;

/// <summary>
/// What an account may need in order to connect. Each network uses only some of these.
///
/// These names are also the end of the name of each setting, eg. <c>TEST1_AT_AccountName</c>.
/// </summary>
public enum NetworkCredentialType
{
    /// <summary>The name of the account, eg. <c>someone.bsky.social</c>. For AT networks.</summary>
    AccountName,

    /// <summary>A password made for an app, not the one you sign in with. For AT networks.</summary>
    AppPassword,

    /// <summary>The server that hosts the account, eg. <c>mastodon.social</c>. Required for Mastodon, and optional for AT networks, where the default is <c>bsky.social</c>.</summary>
    Server,

    /// <summary>What to print before each post. For the console.</summary>
    PrintPrefix,

    /// <summary>The address to post to. Keep it secret, as anyone who has it can post. For Slack and Discord.</summary>
    IncomingWebhookUrl,

    /// <summary>Lets an app act for the account. Keep it secret. For Mastodon.</summary>
    AccessToken,

    /// <summary>The token of a Slack app, which starts with <c>xoxb-</c>. Keep it secret.</summary>
    BotToken,

    /// <summary>The Slack channel to post in: its name, or its ID if it's private.</summary>
    Channel,

    /// <summary>Whether a Discord webhook belongs to a forum: <c>true</c> or <c>false</c>. Leave out for Presence to find out.</summary>
    Forum
}
