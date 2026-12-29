namespace Presence.SocialFormat.Lib.Networks;

/// <summary>The kinds of social network that Presence knows about.</summary>
public enum SocialNetwork
{
    // Each needs a composer in this project, and an account and a connection in Presence.Posting.Lib. Tests check for them.

    /// <summary>Prints posts to the console, for testing.</summary>
    Console,

    /// <summary>A network that uses the AT Protocol, such as Bluesky.</summary>
    AT,

    /// <summary>A Slack channel, through an incoming webhook.</summary>
    SlackWebhook
}
