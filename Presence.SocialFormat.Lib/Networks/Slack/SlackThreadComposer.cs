using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Thread.Composition;

namespace Presence.SocialFormat.Lib.Networks.Slack;

/// <summary>Composes threads for a Slack webhook.</summary>
public class SlackThreadComposer : SimpleThreadComposer
{
    /// <summary>The usual rules for a thread: a number after each post, tags on the first post, and up to 4 images in each.</summary>
    public static readonly ThreadCompositionRules SlackThreadCompositionRules = new()
    {
        TagsOnAllPosts = false,
        TagsOnFirstPost = true,
        OnlyCountThreads = true,
        PostCounterPrefix = false,
        PostCounterSuffix = true,
        MaxImagesPerPost = 4,
        ImageOverflowRule = ImageOverflowRule.OverflowIntoNextPost,
        ImageOverflowText = ThreadCompositionRules.DefaultImageOverflowText,
    };

    /// <summary>
    /// The usual rules for a post: up to 4,000 characters, with links shown as their text.
    ///
    /// NB. Everything that's sent counts, including the addresses of links. Slack divides longer messages itself, even in the
    /// middle of a link, and can lose the end of very long ones.
    /// </summary>
    public static readonly PostRenderRules SlackPostRenderRules = new()
    {
        MaxLength = 4000,
        CountLength = SlackMrkdwn.CountLength,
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
    public SlackThreadComposer(ThreadCompositionRules? threadRules = null, PostRenderRules? postRules = null, ICounterCreator? counterCreator = null)
        : this(SocialNetwork.SlackWebhook, threadRules, postRules, counterCreator)
    {
    }

    /// <summary>For the other ways to reach Slack, which have the same rules.</summary>
    private protected SlackThreadComposer(SocialNetwork network, ThreadCompositionRules? threadRules, PostRenderRules? postRules, ICounterCreator? counterCreator) : base(
            network,
            threadRules ?? SlackThreadCompositionRules,
            postRules ?? SlackPostRenderRules,
            counterCreator)
    {
    }
}