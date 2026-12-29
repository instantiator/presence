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

    public Tuple<SocialSnippet?, SocialSnippet?> Divide(int space, PostRenderRules rules)
    {
        if (!MayDivide) { throw new InvalidOperationException($"Cannot divide a {SnippetType} snippet"); }

        // easy case - if the snippet fits in the current post, add it
        if (string.IsNullOrWhiteSpace(Text) || Text.Length < space)
        {
            return new Tuple<SocialSnippet?, SocialSnippet?>(this, null);
        }

        var remainingWords = Text.Split(rules.SplitSnippetTextOn).ToList();

        if (remainingWords.First().Length >= space)
        {
            return new Tuple<SocialSnippet?, SocialSnippet?>(null, this);
        }

        var firstWords = new List<string>();
        // while the next word will fit...
        while (string.Join(rules.WordSpace, firstWords.Append(remainingWords.First())).Length < space)
        {
            // pop the next word, and append to first words
            firstWords.Add(remainingWords.First());
            remainingWords.RemoveAt(0);
        }

        // images go on the first snippet
        var first = new SocialSnippet
        {
            SnippetType = SnippetType,
            Reference = Reference,
            Text = string.Join(rules.WordSpace, firstWords),
            Images = Images,
            NoSpaceBefore = NoSpaceBefore
        };

        return new Tuple<SocialSnippet?, SocialSnippet?>(first, Remainder(string.Join(rules.WordSpace, remainingWords)));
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

        var remainingWords = Text.Split(rules.SplitSnippetTextOn).ToList();
        var fittedWords = new List<string>();

        while (remainingWords.Count > 0 && string.Join(rules.WordSpace, fittedWords.Append(remainingWords.First())).Length <= textSpace)
        {
            // pop the next word, and append to first words
            fittedWords.Add(remainingWords.First());
            remainingWords.RemoveAt(0);
        }

        var kept = string.Join(rules.WordSpace, fittedWords);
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