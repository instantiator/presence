namespace Presence.SocialFormat.Lib.Networks;

/// <summary>Where threads can be posted.</summary>
public enum SocialNetwork
{
    // Each needs a composer in this project, and an account and a connection in Presence.Posting.Lib. Tests check for them.

    /// <summary>Prints posts to the console, for testing.</summary>
    Console,

    /// <summary>A network that uses the AT Protocol, such as Bluesky.</summary>
    AT,

    /// <summary>A Slack channel, through an incoming webhook.</summary>
    SlackWebhook,

    /// <summary>Your account on any Mastodon server, eg. <c>mastodon.social</c>.</summary>
    Mastodon,

    /// <summary>A Discord channel, through a webhook.</summary>
    DiscordWebhook,

    /// <summary>A Slack channel, through a Slack app. It can upload images, reply and delete, which a webhook can't.</summary>
    Slack
}
