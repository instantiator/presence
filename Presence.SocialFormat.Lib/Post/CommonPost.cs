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

    public bool Fits(params IEnumerable<SocialSnippet> snippets) =>
        !MarkedComplete && ComposeText(Rules, Prefix, Message.Concat(snippets), Suffix).Length <= Rules.MaxLength;

    public string ComposeText() => ComposeText(Rules, Prefix, Message, Suffix);

    public static string ComposeText(PostRenderRules rules, IEnumerable<SocialSnippet> prefix, IEnumerable<SocialSnippet> message, IEnumerable<SocialSnippet> suffix)
    {
        return string.Join(string.Empty, Compose(rules, prefix, message, suffix).Select(t => t.Item2));
    }

    public IEnumerable<Tuple<SocialSnippet?, string>> Compose() => Compose(Rules, Prefix, Message, Suffix);

    public static IEnumerable<Tuple<SocialSnippet?, string>> Compose(PostRenderRules rules, IEnumerable<SocialSnippet> prefix, IEnumerable<SocialSnippet> message, IEnumerable<SocialSnippet> suffix)
    {
        return Join(rules, prefix)
            .Append(new Tuple<SocialSnippet?, string>(null, prefix.Any() && message.Any() ? rules.PrefixToMainJoin : string.Empty))
            .Concat(Join(rules, message))
            .Append(new Tuple<SocialSnippet?, string>(null, message.Any() && suffix.Any() ? rules.MainToSuffixJoin : string.Empty))
            .Concat(Join(rules, suffix));
    }

    /// <summary>
    /// Composes each snippet, with a space between them unless <see cref="SocialSnippet.NoSpaceBefore"/> says otherwise.
    /// </summary>
    private static IEnumerable<Tuple<SocialSnippet?, string>> Join(PostRenderRules rules, IEnumerable<SocialSnippet> snippets)
    {
        var first = true;
        foreach (var snippet in snippets)
        {
            if (!first && !snippet.NoSpaceBefore) { yield return new Tuple<SocialSnippet?, string>(null, rules.WordSpace); }
            yield return new Tuple<SocialSnippet?, string>(snippet, snippet.Compose(rules));
            first = false;
        }
    }
}
