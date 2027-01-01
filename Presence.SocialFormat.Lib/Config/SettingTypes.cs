using Presence.SocialFormat.Lib.Networks;

namespace Presence.SocialFormat.Lib.Config;

/// <summary>
/// Every setting that an account can have, with its networks, values and description.
///
/// To add a setting, add it here, to <c>NetworkCredentialType</c> in Presence.Posting.Lib, and to the examples in <c>config/</c>. Tests check that they agree.
/// The JSON schema is generated from this, by <c>scripts/update-schema.sh</c>.
/// </summary>
public static class SettingTypes
{
    /// <summary>The most characters in one post.</summary>
    public const string MaxLength = "MaxLength";

    /// <summary>Whether every post has the thread's tags, or only the first.</summary>
    public const string TagsOnAllPosts = "TagsOnAllPosts";

    /// <summary>Whether the posts of a thread are numbered.</summary>
    public const string PostNumbers = "PostNumbers";

    private static readonly string[] TrueOrFalse = ["true", "false"];

    private static readonly string[] StopOrSkip = ["stop", "skip"];

    /// <summary>Begins the description of anything secret.</summary>
    private const string SecretWarning = "Secret: keep it out of source control, and don't share it.";

    /// <summary>
    /// The settings. If one means something else on another network, it has an entry for each.
    ///
    /// NB. Anything secret has to be a credential, as the others are written in the formatted thread.
    /// </summary>
    public static IReadOnlyList<SettingType> All { get; } =
    [
        new(MaxLength, Enum.GetValues<SocialNetwork>())
        {
            Description = "The most characters in one post. Longer text continues in the next post. Used when the thread is formatted.",
            Default = network => $"{UsualLength(network)}",
            IsForFormatting = true
        },
        new(TagsOnAllPosts, Enum.GetValues<SocialNetwork>())
        {
            Description = "true: put the thread's tags on every post, so each has less room for text. false: only on the first post. Used when the thread is formatted.",
            Default = network => ComposerFactory.ForNetwork(network).ThreadRules.TagsOnAllPosts ? "true" : "false",
            Values = TrueOrFalse,
            IsForFormatting = true
        },
        new(PostNumbers, Enum.GetValues<SocialNetwork>())
        {
            Description = "true: number the posts of a thread. false: leave the numbers out, so each post has a little more room for text. A single post is never numbered. Used when the thread is formatted.",
            Default = network => ComposerFactory.ForNetwork(network).ThreadRules is { PostCounterPrefix: true } or { PostCounterSuffix: true } ? "true" : "false",
            Values = TrueOrFalse,
            IsForFormatting = true
        },
        new("Visibility", SocialNetwork.Mastodon)
        {
            Description = "Who can see posts. public: everyone. quiet-public: everyone, but it's left out of trends and public timelines. followers: only followers, and anyone mentioned.",
            Default = _ => "the account's own preference, which may be public",
            Values = ["public", "quiet-public", "followers"]
        },
        new("Silent", SocialNetwork.DiscordWebhook)
        {
            Description = "true: post without notifying people.",
            Default = _ => "false",
            Values = TrueOrFalse
        },
        new("Forum", SocialNetwork.DiscordWebhook)
        {
            Description = "Whether the webhook belongs to a forum.",
            Default = _ => "Presence finds out",
            Values = TrueOrFalse
        },
        new("IfImageRefused", SocialNetwork.AT, SocialNetwork.Mastodon, SocialNetwork.DiscordWebhook, SocialNetwork.Slack, SocialNetwork.SlackWebhook)
        {
            Description = "What to do if the network refuses an image. stop: an error, and the post isn't sent. skip: send the post without the image, and give a warning.",
            Default = _ => "stop",
            Values = StopOrSkip
        },
        new("IfImageRefused", SocialNetwork.Console)
        {
            Description = "Accepted so that you can try a configuration, but it does nothing here, as no image is ever refused.",
            Values = StopOrSkip
        },

        new("AccountName", SocialNetwork.AT) { IsCredential = true, Description = "The account's name, eg. someone.bsky.social." },
        new("AppPassword", SocialNetwork.AT) { IsCredential = true, Description = $"{SecretWarning} An app password, not the one you sign in with." },
        new("Server", SocialNetwork.AT)
        {
            IsCredential = true,
            Description = "The server that hosts the account, eg. pds.example.com.",
            Default = _ => "bsky.social"
        },
        new("Server", SocialNetwork.Mastodon) { IsCredential = true, Description = "The server where you sign in, eg. mastodon.social." },
        new("AccessToken", SocialNetwork.Mastodon)
        {
            IsCredential = true,
            Description = $"{SecretWarning} The access token of an application that you made in the account's preferences."
        },
        new("IncomingWebhookUrl", SocialNetwork.DiscordWebhook) { IsCredential = true, Description = $"{SecretWarning} The webhook's address, copied from Discord." },
        new("IncomingWebhookUrl", SocialNetwork.SlackWebhook) { IsCredential = true, Description = $"{SecretWarning} The webhook's address, copied from Slack." },
        new("BotToken", SocialNetwork.Slack) { IsCredential = true, Description = $"{SecretWarning} The app's Bot User OAuth Token, which starts with xoxb-." },
        new("Channel", SocialNetwork.Slack) { IsCredential = true, Description = "The channel's name, eg. announcements. For a private channel, its ID." },
        new("PrintPrefix", SocialNetwork.Console) { IsCredential = true, Description = "What to print before each post, eg. news>." }
    ];

    /// <summary>The most that <see cref="MaxLength"/> can be. Null if there's no fixed limit: Mastodon's is each server's own choice, and the console has none.</summary>
    public static int? LongestPost(SocialNetwork network)
        => network is SocialNetwork.Mastodon or SocialNetwork.Console ? null : UsualLength(network);

    private static int UsualLength(SocialNetwork network) => ComposerFactory.ForNetwork(network).PostRules.MaxLength;

    /// <summary>The settings that an account on a network can have.</summary>
    public static IEnumerable<SettingType> For(SocialNetwork network) => All.Where(type => type.Networks.Contains(network));

    /// <summary>Finds a setting by its name, in any case. Null if the network doesn't have it.</summary>
    public static SettingType? Find(SocialNetwork network, string name)
        => For(network).FirstOrDefault(type => type.Name.Equals(name, StringComparison.OrdinalIgnoreCase));

    /// <summary>The error for a setting that the network doesn't have.</summary>
    /// <param name="name">The full name of the setting, as it was written.</param>
    /// <param name="network">The network that it was given for.</param>
    public static string NotRecognised(string name, SocialNetwork network)
        => $"Setting not recognised: {name}. {network} accounts accept: {string.Join(", ", For(network).Select(type => type.Name).Order())}";
}
