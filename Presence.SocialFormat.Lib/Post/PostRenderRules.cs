using System.Text.Json.Serialization;

namespace Presence.SocialFormat.Lib.Post;

/// <summary>
/// How to write each post for a network.
///
/// To change some of a network's rules, begin with its own: <c>ATThreadComposer.AtPostRenderRules with { MaxLength = 200 }</c>.
///
/// NB. Unless <see cref="CountLength"/> says otherwise, lengths are in characters, as <see cref="string.Length"/> counts them.
/// Most emoji count as 2 or more.
/// </summary>
public readonly struct PostRenderRules
{
    /// <summary>A post needs more room than this for its message, once it has a number and tags. Otherwise, composing fails.</summary>
    public required int MinAcceptableSpace { get; init; }

    /// <summary>The greatest length of a post, including its number and tags.</summary>
    public required int MaxLength { get; init; }

    /// <summary>
    /// How the network counts text towards <see cref="MaxLength"/>. Leave out to count characters.
    ///
    /// It's given text as the post shows it, and the snippet that the text belongs to, eg. a link whose address also counts.
    /// The snippet is null for the space between snippets, and for all but the start of a snippet that is being cut to fit.
    ///
    /// NB. The text can be empty. This mustn't raise errors.
    /// </summary>
    [JsonIgnore]
    public Func<SocialSnippet?, string, int>? CountLength { get; init; }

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

    /// <summary>The length of some text, as the network counts it.</summary>
    internal int Count(SocialSnippet? snippet, string text) => CountLength?.Invoke(snippet, text) ?? text.Length;
}
