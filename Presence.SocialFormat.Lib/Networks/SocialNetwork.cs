namespace Presence.SocialFormat.Lib.Networks;

/// <summary>Where threads can be posted. The summary of each is also its description in the JSON schema.</summary>
public enum SocialNetwork
{
    // Each needs a composer in this project, and an account and a connection in Presence.Posting.Lib. Tests check for them.

    /// <summary>Prints posts instead of sending them, to try things out.</summary>
    Console,

    /// <summary>Bluesky, and other networks that use the AT Protocol.</summary>
    AT,

    /// <summary>A Slack channel, through an incoming webhook.</summary>
    SlackWebhook,

    /// <summary>An account on any Mastodon server.</summary>
    Mastodon,

    /// <summary>A Discord channel or forum, through a webhook.</summary>
    DiscordWebhook,

    /// <summary>A Slack channel, through a Slack app. It can upload images, reply and delete, which a webhook can't.</summary>
    Slack
}
