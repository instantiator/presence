using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Post;

namespace Presence.SocialFormat.Lib.Thread.Composition;

/// <summary>
/// Composes threads by whatever rules you give it.
///
/// It's also the base for the composer of each network. To support a network, extend this with the network's usual rules.
/// </summary>
public class SimpleThreadComposer : AbstractThreadComposer
{
    /// <summary>The default rules for a thread: a number before each post, tags on every post, and up to 4 images in each.</summary>
    public static readonly ThreadCompositionRules SimpleThreadCompositionRules = new ThreadCompositionRules
    {
        OnlyCountThreads = true,
        TagsOnAllPosts = true,
        TagsOnFirstPost = false,
        PostCounterPrefix = true,
        PostCounterSuffix = false,
        MaxImagesPerPost = 4,
        ImageOverflowRule = ImageOverflowRule.OverflowIntoNextPost,
        ImageOverflowText = ThreadCompositionRules.DefaultImageOverflowText,
    };

    /// <summary>The default rules for a post: up to 100 characters, with links shown as their text.</summary>
    public static readonly PostRenderRules SimplePostRenderRules = new PostRenderRules
    {
        MaxLength = 100,
        WordSpace = " ",
        PrefixToMainJoin = " ",
        MainToSuffixJoin = "\n",
        MinAcceptableSpace = 10,
        ShowLinkUrls = false,
        SplitSnippetTextOn = [' ', '\n'],
        TruncationMark = "…"
    };

    private readonly ICounterCreator? counterCreator;

    /// <summary>Creates a composer.</summary>
    /// <param name="network">The network that the threads are for. This doesn't affect the rules.</param>
    /// <param name="threadRules">How to arrange the thread. Leave out for <see cref="SimpleThreadCompositionRules"/>.</param>
    /// <param name="postRules">How to write each post. Leave out for <see cref="SimplePostRenderRules"/>.</param>
    /// <param name="counterCreator">Writes the number of each post. Leave out for <c>1.</c> before a post, or <c>/1</c> after it.</param>
    public SimpleThreadComposer(SocialNetwork network = SocialNetwork.Console, ThreadCompositionRules? threadRules = null, PostRenderRules? postRules = null, ICounterCreator? counterCreator = null)
        : base(network, threadRules ?? SimpleThreadCompositionRules, postRules ?? SimplePostRenderRules)
    {
        this.counterCreator = counterCreator;
    }

    /// <inheritdoc/>
    protected override SocialSnippet CreatePostCounter(int index)
    {
        return new SocialSnippet()
        {
            Text = counterCreator?.CreatePostCounter(index, ThreadRules, PostRules)
                ?? (ThreadRules.PostCounterPrefix ? $"{index + 1}." : $"/{index + 1}"),
            SnippetType = SnippetType.Counter,
        };
    }

}