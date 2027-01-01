namespace Presence.SocialFormat.Lib.Thread.Composition;

/// <summary>What to do with the images that a post has no room for.</summary>
public enum ImageOverflowRule
{
    /// <summary>Leave them out.</summary>
    DropImages,

    /// <summary>Move them to the next post, adding one to the end of the thread if there isn't a next.</summary>
    OverflowIntoNextPost,

    /// <summary>Add a new post for them, straight after.</summary>
    OverflowInsertNewPost
}

/// <summary>
/// How to arrange posts into a thread for a network.
///
/// To change some of a network's rules, begin with its own: <c>ATThreadComposer.AtThreadCompositionRules with { TagsOnAllPosts = true }</c>.
/// </summary>
public readonly record struct ThreadCompositionRules
{
    /// <summary>What every network's own rules have as their <see cref="ImageOverflowText"/>.</summary>
    public const string DefaultImageOverflowText = "(continued...)";

    /// <summary>Whether to add the tags to every post.</summary>
    public required bool TagsOnAllPosts { get; init; }

    /// <summary>Whether to add the tags to the first post. If neither this nor <see cref="TagsOnAllPosts"/> is set, tags are left out.</summary>
    public required bool TagsOnFirstPost { get; init; }

    /// <summary>Whether to begin each post with its number.</summary>
    public required bool PostCounterPrefix { get; init; }

    /// <summary>Whether to end each post with its number.</summary>
    public required bool PostCounterSuffix { get; init; }

    /// <summary>Whether to leave out the number if there is only one post, so its text can use that space.</summary>
    public required bool OnlyCountThreads { get; init; }

    /// <summary>The limit for each post. <see cref="ImageOverflowRule"/> says what happens to the rest.</summary>
    public required int MaxImagesPerPost { get; init; }

    /// <summary>What to do with images over the limit.</summary>
    public required ImageOverflowRule ImageOverflowRule { get; init; }

    /// <summary>What to say in a post that was added only for images, eg. <c>(continued...)</c>.</summary>
    public required string ImageOverflowText { get; init; }
}
