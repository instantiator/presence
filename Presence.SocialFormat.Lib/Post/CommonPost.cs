namespace Presence.SocialFormat.Lib.Post;

public class CommonPost
{
    public CommonPost(int index, PostRenderRules rules)
    {
        Index = index;
        Rules = rules;
    }

    public int Index { get; set; }
    public PostRenderRules Rules { get; private set; }

    public IEnumerable<SocialSnippet> Prefix { get; set; } = new List<SocialSnippet>();
    public IEnumerable<SocialSnippet> Message { get; set; } = new List<SocialSnippet>();
    public IEnumerable<SocialSnippet> Suffix { get; set; } = new List<SocialSnippet>();
    public IList<CommonPostImage> Images { get; set; } = new List<CommonPostImage>();
    public int Length => ComposeText(Rules, Prefix, Message, Suffix).Length;
    public bool MarkedComplete { get; set; }

    public int MessageSpace =>
        MarkedComplete ? 0 :
            Rules.MaxLength -
            Length -
            (Prefix.Any() && !Message.Any() ? Rules.PrefixToMainJoin.Length : 0) -
            (Suffix.Any() && !Message.Any() ? Rules.MainToSuffixJoin.Length : 0);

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
            ? length + snippets.Sum(snippet => (snippet.NoSpaceBefore ? 0 : Rules.WordSpace.Length) + snippet.Compose(Rules).Length)
            : ComposeText(Rules, Prefix, Message.Concat(snippets), Suffix).Length;

    public string ComposeText() => ComposeText(Rules, Prefix, Message, Suffix);

    public static string ComposeText(PostRenderRules rules, IEnumerable<SocialSnippet> prefix, IEnumerable<SocialSnippet> message, IEnumerable<SocialSnippet> suffix)
    {
        return string.Join(string.Empty, Compose(rules, prefix, message, suffix).Select(part => part.Text));
    }

    public IEnumerable<(SocialSnippet? Snippet, string Text)> Compose() => Compose(Rules, Prefix, Message, Suffix);

    public static IEnumerable<(SocialSnippet? Snippet, string Text)> Compose(PostRenderRules rules, IEnumerable<SocialSnippet> prefix, IEnumerable<SocialSnippet> message, IEnumerable<SocialSnippet> suffix)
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
