using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Presence.SocialFormat.Lib.Post;

/// <summary>
/// A post, as the snippets it's made from: a prefix, then the message, then a suffix.
///
/// <see cref="Thread.Builder.ThreadBuilder"/> creates these for you. Create one yourself to send a single post, exactly as you wrote it.
/// </summary>
public partial class CommonPost
{
    /// <summary>Creates an empty post.</summary>
    /// <param name="index">Its position in the thread, from 0.</param>
    /// <param name="rules">How to write it for a network, eg. <see cref="Networks.AT.ATThreadComposer.AtPostRenderRules"/>.</param>
    public CommonPost(int index, PostRenderRules rules)
    {
        Index = index;
        Rules = rules;
    }

    /// <summary>The post's position in the thread, from 0.</summary>
    public int Index { get; set; }

    /// <summary>
    /// A title for the thread that this post starts. Only networks that need one use it, such as a Discord forum.
    ///
    /// NB. Only the first post of a thread has one.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Title { get; set; }

    /// <summary>How the post is written for its network.</summary>
    public PostRenderRules Rules { get; private set; }

    /// <summary>What comes before the message, such as the post's number.</summary>
    public IEnumerable<SocialSnippet> Prefix { get; set; } = new List<SocialSnippet>();

    /// <summary>What the post says.</summary>
    public IEnumerable<SocialSnippet> Message { get; set; } = new List<SocialSnippet>();

    /// <summary>What comes after the message, such as tags.</summary>
    public IEnumerable<SocialSnippet> Suffix { get; set; } = new List<SocialSnippet>();

    /// <summary>Attached alongside the text, in this order. The network's rules limit how many there can be.</summary>
    public IList<CommonPostImage> Images { get; set; } = new List<CommonPostImage>();

    /// <summary>
    /// The length of the composed text, as the network counts it. See <see cref="PostRenderRules.CountLength"/>.
    ///
    /// NB. For a post read from JSON, it's the number of characters, as JSON can't hold that rule.
    /// </summary>
    public int Length => Measure(Compose());

    /// <summary>Whether the composer has finished with this post, so that whatever comes next goes into another.</summary>
    internal bool MarkedComplete { get; set; }

    /// <summary>How many more characters fit in the message.</summary>
    internal int MessageSpace =>
        MarkedComplete ? 0 :
            Rules.MaxLength -
            Length -
            (Prefix.Any() && !Message.Any() ? Rules.Count(null, Rules.PrefixToMainJoin) : 0) -
            (Suffix.Any() && !Message.Any() ? Rules.Count(null, Rules.MainToSuffixJoin) : 0);

    /// <summary>The length after the last <see cref="Add"/>, so that a long post isn't measured again for each snippet.</summary>
    private int? lengthSoFar;

    /// <summary>Whether snippets can be added to the end of the message, without making the post too long.</summary>
    internal bool Fits(params IEnumerable<SocialSnippet> snippets) => !MarkedComplete && LengthWith(snippets) <= Rules.MaxLength;

    /// <summary>
    /// Adds a snippet to the end of the message.
    ///
    /// NB. Only for a post that is being composed: once this is used, change the post in no other way until it's finished.
    /// </summary>
    internal void Add(SocialSnippet snippet)
    {
        lengthSoFar = LengthWith([snippet]);
        Message = Message.Append(snippet);
    }

    private int LengthWith(IEnumerable<SocialSnippet> snippets) =>
        lengthSoFar is { } length
            ? length + snippets.Sum(snippet => (snippet.NoSpaceBefore ? 0 : Rules.Count(null, Rules.WordSpace)) + Rules.Count(snippet, snippet.Compose(Rules)))
            : Measure(Compose(Rules, Prefix, Message.Concat(snippets), Suffix));

    private int Measure(IEnumerable<(SocialSnippet? Snippet, string Text)> parts) => parts.Sum(part => Rules.Count(part.Snippet, part.Text));

    /// <summary>
    /// The whole post as plain text.
    ///
    /// NB. Unless its rules show addresses, this doesn't say where links lead. Use <see cref="Compose()"/> to add them in the network's own way.
    /// </summary>
    public string ComposeText() => string.Concat(Compose().Select(part => part.Text));

    /// <summary>
    /// The text of the post in parts, each with the snippet it came from.
    ///
    /// The snippet is null for a space or line break between snippets. A part's text can be empty.
    /// </summary>
    public IEnumerable<(SocialSnippet? Snippet, string Text)> Compose() => Compose(Rules, Prefix, Message, Suffix);

    /// <summary>What to call the post if nobody gave it a title: its first sentence, or else the description of its first image, or else its tags.</summary>
    internal string DefaultTitle()
    {
        var message = string.Concat(Join(Rules, Message).Select(part => part.Text)).Trim();
        return message.Length > 0
            ? FirstSentence().Match(message).Value
            : Images.FirstOrDefault()?.AltText ?? ComposeText();
    }

    /// <summary>Text up to the end of a sentence or line. A full stop inside a word doesn't count, as in <c>0.4.0</c>.</summary>
    [GeneratedRegex(@"^.+?([.!?…]+[""'”’)*_]*(?=\s|$)|[。！？]|(?=\n|$))")]
    private static partial Regex FirstSentence();

    private static IEnumerable<(SocialSnippet? Snippet, string Text)> Compose(PostRenderRules rules, IEnumerable<SocialSnippet> prefix, IEnumerable<SocialSnippet> message, IEnumerable<SocialSnippet> suffix)
    {
        return Join(rules, prefix)
            .Append((null, prefix.Any() && message.Any() ? rules.PrefixToMainJoin : string.Empty))
            .Concat(Join(rules, message))
            .Append((null, message.Any() && suffix.Any() ? rules.MainToSuffixJoin : string.Empty))
            .Concat(Join(rules, suffix));
    }

    /// <summary>
    /// Composes each snippet, with a space between them unless <see cref="SocialSnippet.NoSpaceBefore"/> says otherwise.
    /// </summary>
    private static IEnumerable<(SocialSnippet? Snippet, string Text)> Join(PostRenderRules rules, IEnumerable<SocialSnippet> snippets)
    {
        var first = true;
        foreach (var snippet in snippets)
        {
            if (!first && !snippet.NoSpaceBefore) { yield return (null, rules.WordSpace); }
            yield return (snippet, snippet.Compose(rules));
            first = false;
        }
    }
}
