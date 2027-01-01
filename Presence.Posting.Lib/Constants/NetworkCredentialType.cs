using Presence.SocialFormat.Lib.Config;

namespace Presence.Posting.Lib.Constants;

/// <summary>
/// What an account can be given: what it needs in order to connect, and settings that change how threads are posted.
///
/// Each network uses only some of these. <see cref="SettingTypes"/> says which, and what values they can have.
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
    Forum,

    /// <summary>The most characters in one post. This is used when the thread is formatted, so it changes nothing when posting.</summary>
    MaxLength,

    /// <summary>Whether every post has the thread's tags: <c>true</c>, or <c>false</c> for only the first. This is used when the thread is formatted, so it changes nothing when posting.</summary>
    TagsOnAllPosts,

    /// <summary>Whether the posts of a thread are numbered: <c>true</c> or <c>false</c>. This is used when the thread is formatted, so it changes nothing when posting.</summary>
    PostNumbers,

    /// <summary>Who can see a Mastodon post: <c>public</c>, <c>quiet-public</c> or <c>followers</c>. Leave out for the account's own choice.</summary>
    Visibility,

    /// <summary>Whether to post to Discord without notifying people: <c>true</c> or <c>false</c>, which is the default.</summary>
    Silent,

    /// <summary>What to do if the network refuses an image: <c>stop</c> with an error, which is the default, or <c>skip</c> the image.</summary>
    IfImageRefused
}
