using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Thread.Composition;

namespace Presence.SocialFormat.Lib.Networks.AT;

/// <summary>Composes threads for AT Protocol networks, such as Bluesky.</summary>
public class ATThreadComposer : SimpleThreadComposer
{
    /// <summary>The usual rules for a thread: a number before each post, tags on the first post, and up to 4 images in each.</summary>
    public static readonly ThreadCompositionRules AtThreadCompositionRules = new()
    {
        TagsOnAllPosts = false,
        TagsOnFirstPost = true,
        OnlyCountThreads = true,
        PostCounterPrefix = true,
        PostCounterSuffix = false,
        MaxImagesPerPost = 4,
        ImageOverflowRule = ImageOverflowRule.OverflowIntoNextPost,
        ImageOverflowText = ThreadCompositionRules.DefaultImageOverflowText,
    };

    /// <summary>The usual rules for a post: up to 300 characters, with links shown as their text.</summary>
    public static readonly PostRenderRules AtPostRenderRules = new()
    {
        MaxLength = 300,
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
    public ATThreadComposer(ThreadCompositionRules? threadRules = null, PostRenderRules? postRules = null, ICounterCreator? counterCreator = null) : base(
            SocialNetwork.AT,
            threadRules ?? AtThreadCompositionRules,
            postRules ?? AtPostRenderRules,
            counterCreator)
    {
    }
}