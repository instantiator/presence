using System.Globalization;
using System.Text.Json.Serialization;

namespace Presence.SocialFormat.Lib.Post;

/// <summary>What a <see cref="SocialSnippet"/> is, which decides how its <see cref="SocialSnippet.Text"/> and <see cref="SocialSnippet.Reference"/> are used.</summary>
public enum SnippetType
{
    /// <summary>The number of a post. Composers add these, so you don't need to.</summary>
    Counter,

    /// <summary>Plain text of any length. It's divided between posts if it doesn't fit in one.</summary>
    Text,

    /// <summary>A link: the text to show, with the address as the reference.</summary>
    Link,

    /// <summary>A hashtag. The <c>#</c> is optional.</summary>
    Tag,

    /// <summary>Starts a new post. It has no text.</summary>
    Break,

    /// <summary>An image to attach to the post: a description as the text, with the address as the reference.</summary>
    Image,
}

/// <summary>
/// A piece of a thread, such as some text, a link or a tag.
///
/// Snippets are joined with a space between them. See <see cref="NoSpaceBefore"/> for the exception.
/// </summary>
/// <example>
/// <code>
/// new SocialSnippet("Read the")
/// new SocialSnippet("guide", SnippetType.Link, "https://instantiator.dev/presence")
/// new SocialSnippet(".") { NoSpaceBefore = true }
/// </code>
/// </example>
public class SocialSnippet
{
    /// <summary>Creates a text snippet, for you to set the properties of.</summary>
    public SocialSnippet()
    {
    }

    /// <summary>Creates a snippet.</summary>
    /// <param name="text">The text to show, or a description if it's an image.</param>
    /// <param name="snippetType">What the snippet is.</param>
    /// <param name="reference">The address of a link or image. Leave out for anything else.</param>
    /// <param name="images">Images to attach to the post that this snippet goes into.</param>
    public SocialSnippet(string text, SnippetType snippetType = SnippetType.Text, string? reference = null, IEnumerable<SocialSnippetImage>? images = null)
    {
        Text = text;
        SnippetType = snippetType;
        Reference = reference;
        if (images != null) { Images.AddRange(images); }
    }

    /// <summary>The text to show, or a description if it's an image.</summary>
    public string? Text { get; init; }

    /// <summary>What the snippet is. Text, unless you say otherwise.</summary>
    public SnippetType SnippetType { get; set; } = SnippetType.Text;

    /// <summary>Images to attach to the post that this snippet goes into. If it's divided, they go with the first part.</summary>
    public List<SocialSnippetImage> Images { get; set; } = new List<SocialSnippetImage>();

    /// <summary>Where a link leads, or where an image is. An image can be a file, eg. <c>file:images/icon.png</c>.</summary>
    public string? Reference { get; set; }

    /// <summary>
    /// Whether this directly follows the snippet before it, eg. the full stop after a link. The two are kept in the same post if possible.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool NoSpaceBefore { get; set; }

    /// <summary>Whether this can be shared between posts. Only text can: half a link or tag would mean something else.</summary>
    internal bool MayDivide => SnippetType == SnippetType.Text;

    /// <summary>Whether this still makes sense with its text cut short.</summary>
    internal bool MayTruncate => SnippetType is SnippetType.Text or SnippetType.Link;

    /// <summary>
    /// Divides the text between words, so that the first part is shorter than the space.
    /// </summary>
    /// <returns>The first part, which keeps any images, or null if not even a word fits. Then what's left, or null if it all fits.</returns>
    internal (SocialSnippet? First, SocialSnippet? Leftover) Divide(int space, PostRenderRules rules)
    {
        if (!MayDivide) { throw new InvalidOperationException($"Cannot divide a {SnippetType} snippet"); }

        // easy case - if the snippet fits in the current post, add it
        if (string.IsNullOrWhiteSpace(Text) || rules.Count(this, Text) < space)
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
    internal (SocialSnippet First, SocialSnippet? Leftover) SplitWord(int space, PostRenderRules rules)
    {
        if (!MayDivide) { throw new InvalidOperationException($"Cannot divide a {SnippetType} snippet"); }

        var text = Text ?? string.Empty;
        var length = LengthThatFits(text, space, rules);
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
    /// <exception cref="InvalidOperationException">
    /// The truncation mark doesn't fit, or shorter text doesn't help, eg. as the network also counts a long address.
    /// </exception>
    internal SocialSnippet Truncate(int space, PostRenderRules rules)
    {
        if (!MayTruncate) { throw new InvalidOperationException($"Cannot truncate a {SnippetType} snippet"); }
        if (string.IsNullOrWhiteSpace(Text) || rules.Count(this, Text) <= space)
        {
            return this;
        }
        var textSpace = space - rules.Count(null, rules.TruncationMark);
        if (textSpace < 0) { throw TooLarge(); }

        var words = Text.Split(rules.SplitSnippetTextOn);
        var kept = string.Join(rules.WordSpace, words[..CountThatFit(words, textSpace, rules)]);
        if (string.IsNullOrWhiteSpace(kept)) { kept = Text[..LengthThatFits(Text, textSpace, rules)]; }
        var shortened = kept + rules.TruncationMark;
        // with no truncation mark, there may be nothing left to show
        if (string.IsNullOrWhiteSpace(shortened) || rules.Count(this, shortened) > space) { throw TooLarge(); }

        return new SocialSnippet
        {
            SnippetType = SnippetType,
            Reference = Reference,
            Text = shortened,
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

    /// <summary>
    /// How many of the first words fit in the space, once joined together.
    ///
    /// NB. Only the first is counted as part of this snippet, so that a link's address is counted once.
    /// </summary>
    private int CountThatFit(string[] words, int space, PostRenderRules rules)
    {
        var length = 0;
        for (var count = 0; count < words.Length; count++)
        {
            length += count == 0
                ? rules.Count(this, words[count])
                : rules.Count(null, rules.WordSpace) + rules.Count(null, words[count]);
            if (length > space) { return count; }
        }
        return words.Length;
    }

    /// <summary>
    /// How many of the first characters fit in the space, cutting only between visible characters, as anywhere else
    /// could break an emoji or accent in two.
    /// </summary>
    private int LengthThatFits(string text, int space, PostRenderRules rules)
    {
        var end = 0;
        var used = 0;
        while (end < text.Length)
        {
            var character = StringInfo.GetNextTextElement(text, end);
            used += rules.Count(end == 0 ? this : null, character);
            if (used > space) { break; }
            end += character.Length;
        }
        return end;
    }

    /// <summary>The text to show in a post. Empty for a break or an image.</summary>
    internal string Compose(PostRenderRules rules)
    {
        var output = SnippetType switch
        {
            SnippetType.Text => Text,
            SnippetType.Link => rules.ShowLinkUrls ? ComposeLink() : Text,
            SnippetType.Tag => ComposeTag(Text),
            SnippetType.Image => null,
            SnippetType.Counter => Text,
            SnippetType.Break => null,
            _ => throw new NotSupportedException($"Unsupported snippet type {SnippetType}")
        };

        return output ?? string.Empty;
    }

    /// <summary>The text and then the address, or only the address if the text says nothing more.</summary>
    private string? ComposeLink()
    {
        if (string.IsNullOrWhiteSpace(Reference)) { return Text; }
        return string.IsNullOrWhiteSpace(Text) || Text == Reference ? Reference : $"{Text} ({Reference})";
    }

    private static string? ComposeTag(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) { return tag; }
        if (tag.StartsWith('#')) { return tag; }
        return "#" + tag;
    }
}