namespace Presence.SocialFormat.Lib.Post;

/// <summary>
/// How to write each post for a network.
///
/// To change some of a network's rules, begin with its own: <c>ATThreadComposer.AtPostRenderRules with { MaxLength = 200 }</c>.
///
/// NB. Lengths are in characters, as <see cref="string.Length"/> counts them. Most emoji count as 2 or more.
/// </summary>
public readonly struct PostRenderRules
{
    /// <summary>A post needs more room than this for its message, once it has a number and tags. Otherwise, composing fails.</summary>
    public required int MinAcceptableSpace { get; init; }

    /// <summary>The greatest length of a post, including its number and tags.</summary>
    public required int MaxLength { get; init; }

    /// <summary>Whether to show a link's address in place of its text, for networks that can't link text.</summary>
    public required bool ShowLinkUrls { get; init; }

    /// <summary>What to put between words, and between snippets. Usually a space, and never longer than one character.</summary>
    public required string WordSpace { get; init; }

    /// <summary>Where text can be divided between posts. If null, at any space or line break.</summary>
    public required char[]? SplitSnippetTextOn { get; init; }

    /// <summary>What to put between the start of a post, such as its number, and the message.</summary>
    public required string PrefixToMainJoin { get; init; }

    /// <summary>What to put between the message and the end of a post, such as its tags.</summary>
    public required string MainToSuffixJoin { get; init; }

    /// <summary>What to put at the end of a link's text, if it's shortened to fit a post.</summary>
    public required string TruncationMark { get; init; }
}
