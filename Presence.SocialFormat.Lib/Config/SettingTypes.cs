using Presence.SocialFormat.Lib.Networks;

namespace Presence.SocialFormat.Lib.Config;

/// <summary>
/// Every setting that an account can have, with its networks and values.
///
/// To add a setting, add it here, to <c>NetworkCredentialType</c> in Presence.Posting.Lib, and to <c>docs/presence.schema.json</c>.
/// Tests check that they agree.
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

    /// <summary>The settings. NB. Anything secret has to be a credential, as the others are written in the formatted thread.</summary>
    public static IReadOnlyList<SettingType> All { get; } =
    [
        new(MaxLength, Enum.GetValues<SocialNetwork>()) { IsForFormatting = true },
        new(TagsOnAllPosts, Enum.GetValues<SocialNetwork>()) { Values = TrueOrFalse, IsForFormatting = true },
        new(PostNumbers, Enum.GetValues<SocialNetwork>()) { Values = TrueOrFalse, IsForFormatting = true },
        new("Visibility", SocialNetwork.Mastodon) { Values = ["public", "quiet-public", "followers"] },
        new("Silent", SocialNetwork.DiscordWebhook) { Values = TrueOrFalse },
        new("Forum", SocialNetwork.DiscordWebhook) { Values = TrueOrFalse },
        new("IfImageRefused", SocialNetwork.Console, SocialNetwork.Slack, SocialNetwork.SlackWebhook) { Values = ["stop", "skip"] },

        new("AccountName", SocialNetwork.AT) { IsCredential = true },
        new("AppPassword", SocialNetwork.AT) { IsCredential = true },
        new("Server", SocialNetwork.AT, SocialNetwork.Mastodon) { IsCredential = true },
        new("AccessToken", SocialNetwork.Mastodon) { IsCredential = true },
        new("IncomingWebhookUrl", SocialNetwork.DiscordWebhook, SocialNetwork.SlackWebhook) { IsCredential = true },
        new("BotToken", SocialNetwork.Slack) { IsCredential = true },
        new("Channel", SocialNetwork.Slack) { IsCredential = true },
        new("PrintPrefix", SocialNetwork.Console) { IsCredential = true }
    ];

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
