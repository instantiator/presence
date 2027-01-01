using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Thread.Composition;

namespace Presence.SocialFormat.Lib.Networks.Discord;

/// <summary>Composes threads for Discord.</summary>
public class DiscordThreadComposer : SimpleThreadComposer
{
    /// <summary>The usual rules for a thread: a number after each post, tags on the first post, and up to 10 images in each.</summary>
    public static readonly ThreadCompositionRules DiscordThreadCompositionRules = new()
    {
        TagsOnAllPosts = false,
        TagsOnFirstPost = true,
        OnlyCountThreads = true,
        PostCounterPrefix = false, // Discord would make a list of posts that begin with a number
        PostCounterSuffix = true,
        MaxImagesPerPost = 10,
        ImageOverflowRule = ImageOverflowRule.OverflowIntoNextPost,
        ImageOverflowText = ThreadCompositionRules.DefaultImageOverflowText,
    };

    /// <summary>
    /// The usual rules for a post: up to 2,000 characters, with links shown as their text.
    ///
    /// NB. Everything that's sent counts, including the addresses of links.
    /// </summary>
    public static readonly PostRenderRules DiscordPostRenderRules = new()
    {
        MaxLength = 2000,
        CountLength = DiscordMarkdown.CountLength,
        ShowLinkUrls = false, // link text can be shown
        WordSpace = " ",
        SplitSnippetTextOn = [' ', '\n'],
        PrefixToMainJoin = " ",
        MainToSuffixJoin = " ",
        TruncationMark = "…",
        MinAcceptableSpace = 10,
    };

    /// <summary>Creates a composer, with the usual rules for the network unless you give others.</summary>
    /// <param name="threadRules">Replaces the network's usual rules for the thread. Leave out to keep them.</param>
    /// <param name="postRules">Replaces the network's usual rules for each post. Leave out to keep them.</param>
    /// <param name="counterCreator">Writes the number of each post. Leave out for the usual style.</param>
    public DiscordThreadComposer(ThreadCompositionRules? threadRules = null, PostRenderRules? postRules = null, ICounterCreator? counterCreator = null) : base(
            SocialNetwork.DiscordWebhook,
            threadRules ?? DiscordThreadCompositionRules,
            postRules ?? DiscordPostRenderRules,
            counterCreator)
    {
    }
}
