using System.Globalization;
using System.Text.Json.Serialization;

namespace Presence.SocialFormat.Lib.Post;

public enum SnippetType
{
    Counter,
    Text,
    Link,
    Tag,
    Break,
    Image, // reserved
}

public class SocialSnippet
{
    public SocialSnippet()
    {
    }

    public SocialSnippet(string text, SnippetType snippetType = SnippetType.Text, string? reference = null, IEnumerable<SocialSnippetImage>? images = null)
    {
        Text = text;
        SnippetType = snippetType;
        Reference = reference;
        if (images != null) { Images.AddRange(images); }
    }

    public string? Text { get; init; }
    public SnippetType SnippetType { get; set; } = SnippetType.Text;
    public List<SocialSnippetImage> Images { get; set; } = new List<SocialSnippetImage>();
    public string? Reference { get; set; }

    /// <summary>
    /// Whether this directly follows the snippet before it, eg. the full stop after a link. The two are kept in the same post if possible.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool NoSpaceBefore { get; set; }

    public bool MayDivide => SnippetType == SnippetType.Text;
    public bool MayTruncate => SnippetType is SnippetType.Text or SnippetType.Link;

    public (SocialSnippet? First, SocialSnippet? Leftover) Divide(int space, PostRenderRules rules)
    {
        if (!MayDivide) { throw new InvalidOperationException($"Cannot divide a {SnippetType} snippet"); }

        // easy case - if the snippet fits in the current post, add it
        if (string.IsNullOrWhiteSpace(Text) || Text.Length < space)
        {
            return (this, null);
        }

        var words = Text.Split(rules.SplitSnippetTextOn);
        var count = CountThatFit(words, space - 1, rules);
        if (count == 0) { return (null, this); }

        // images go on the first snippet
        var first = new SocialSnippet
        {
            SnippetType = SnippetType,
            Reference = Reference,
            Text = string.Join(rules.WordSpace, words[..count]),
            Images = Images,
            NoSpaceBefore = NoSpaceBefore
        };

        return (first, Remainder(string.Join(rules.WordSpace, words[count..])));
    }

    /// <summary>
    /// Splits the text where the space runs out, even inside a word, without breaking up a visible character.
    /// </summary>
    /// <param name="space">The greatest length of the first part.</param>
    /// <param name="rules">Say which characters divide words.</param>
    /// <returns>The first part, which keeps any images, and what's left after it.</returns>
    /// <exception cref="InvalidOperationException">Not even the first visible character fits.</exception>
    public (SocialSnippet First, SocialSnippet? Leftover) SplitWord(int space, PostRenderRules rules)
    {
        if (!MayDivide) { throw new InvalidOperationException($"Cannot divide a {SnippetType} snippet"); }

        var text = Text ?? string.Empty;
        var length = LengthThatFits(text, space);
        if (length == 0) { throw TooLarge(); }

        var rest = text[length..];
        // the space after a whole word is replaced by the end of the post
        if (rest.Length > 0 && (rules.SplitSnippetTextOn?.Contains(rest[0]) ?? char.IsWhiteSpace(rest[0])))
        {
            rest = rest[1..];
        }

        return (new SocialSnippet(text[..length], SnippetType, Reference, Images), Remainder(rest));
    }

    /// <summary>
    /// Shortens the text to fit the space, ending with the truncation mark.
    ///
    /// Whole words are kept, unless the first word is too long by itself.
    /// </summary>
    /// <exception cref="InvalidOperationException">The truncation mark doesn't fit.</exception>
    public SocialSnippet Truncate(int space, PostRenderRules rules)
    {
        if (!MayTruncate) { throw new InvalidOperationException($"Cannot truncate a {SnippetType} snippet"); }
        if (string.IsNullOrWhiteSpace(Text) || Text.Length <= space)
        {
            return this;
        }
        var textSpace = space - rules.TruncationMark.Length;
        if (textSpace < 0) { throw TooLarge(); }

        var words = Text.Split(rules.SplitSnippetTextOn);
        var kept = string.Join(rules.WordSpace, words[..CountThatFit(words, textSpace, rules)]);
        if (string.IsNullOrWhiteSpace(kept)) { kept = Text[..LengthThatFits(Text, textSpace)]; }
        // with no truncation mark, there may be nothing left to show
        if (string.IsNullOrWhiteSpace(kept + rules.TruncationMark)) { throw TooLarge(); }

        return new SocialSnippet
        {
            SnippetType = SnippetType,
            Reference = Reference,
            Text = kept + rules.TruncationMark,
            Images = Images,
            NoSpaceBefore = NoSpaceBefore
        };
    }

    /// <summary>
    /// For a post, which holds images apart from its text, without changing the caller's snippet.
    /// </summary>
    internal SocialSnippet WithoutImages() => new() { Text = Text, SnippetType = SnippetType, Reference = Reference, NoSpaceBefore = NoSpaceBefore };

    /// <summary>
    /// Raised when no part of a snippet can go into even an empty post.
    /// </summary>
    internal static InvalidOperationException TooLarge() => new("Snippet too large for blank post, cannot resize");

    /// <summary>Null if only spaces are left, so that a split can never produce a blank post.</summary>
    private SocialSnippet? Remainder(string text) =>
        string.IsNullOrWhiteSpace(text) ? null : new SocialSnippet(text, SnippetType, Reference);

    /// <summary>How many of the first words fit in the space, once joined together.</summary>
    private static int CountThatFit(string[] words, int space, PostRenderRules rules)
    {
        var length = 0;
        for (var count = 0; count < words.Length; count++)
        {
            length += (count > 0 ? rules.WordSpace.Length : 0) + words[count].Length;
            if (length > space) { return count; }
        }
        return words.Length;
    }

    /// <summary>Cuts only between visible characters, as anywhere else could break an emoji or accent in two.</summary>
    private static int LengthThatFits(string text, int space) =>
        StringInfo.ParseCombiningCharacters(text).Append(text.Length).LastOrDefault(end => end <= space);

    public string Compose(PostRenderRules rules)
    {
        var output = SnippetType switch
        {
            SnippetType.Text => Text,
            SnippetType.Link => rules.ShowLinkUrls ? Reference ?? Text : Text,
            SnippetType.Tag => ComposeTag(Text),
            SnippetType.Image => null,
            SnippetType.Counter => Text,
            SnippetType.Break => null,
            _ => throw new NotSupportedException($"Unsupported snippet type {SnippetType}")
        };

        return output ?? string.Empty;
    }

    public static string? ComposeTag(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) { return tag; }
        if (tag.StartsWith('#')) { return tag; }
        return "#" + tag;
    }
}