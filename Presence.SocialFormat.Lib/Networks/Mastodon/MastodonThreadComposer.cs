using System.Text.RegularExpressions;
using Presence.SocialFormat.Lib.Constants;
using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Thread.Composition;

namespace Presence.SocialFormat.Lib.Networks.Mastodon;

/// <summary>Composes threads for Mastodon servers.</summary>
public partial class MastodonThreadComposer : SimpleThreadComposer
{
    /// <summary>Mastodon counts a web address that it links as this many characters, however long it is.</summary>
    private const int AddressLength = 23;

    /// <summary>The usual rules for a thread: a number before each post, tags on the first post, and up to 4 images in each.</summary>
    public static readonly ThreadCompositionRules MastodonThreadCompositionRules = new()
    {
        TagsOnAllPosts = false,
        TagsOnFirstPost = true,
        OnlyCountThreads = true,
        PostCounterPrefix = true,
        PostCounterSuffix = false,
        MaxImagesPerPost = 4,
        ImageOverflowRule = ImageOverflowRule.OverflowIntoNextPost,
        ImageOverflowText = ThreadCompositionRules.DefaultImageOverflowText,
    };

    /// <summary>
    /// The usual rules for a post: up to 500 characters, with each link's address after its text, and tags on their own line.
    ///
    /// Some servers allow longer posts: <c>MastodonPostRenderRules with { MaxLength = 2000 }</c>.
    /// </summary>
    public static readonly PostRenderRules MastodonPostRenderRules = new()
    {
        MaxLength = 500,
        CountLength = CountLength,
        ShowLinkUrls = true, // posts are plain text
        WordSpace = " ",
        SplitSnippetTextOn = [' ', '\n'],
        PrefixToMainJoin = " ",
        MainToSuffixJoin = "\n\n",
        TruncationMark = "…",
        MinAcceptableSpace = 10,
    };

    /// <summary>Creates a composer, with the usual rules for the network unless you give others.</summary>
    /// <param name="threadRules">Replaces the network's usual rules for the thread. Leave out to keep them.</param>
    /// <param name="postRules">Replaces the network's usual rules for each post. Leave out to keep them.</param>
    /// <param name="counterCreator">Writes the number of each post. Leave out for the usual style.</param>
    public MastodonThreadComposer(ThreadCompositionRules? threadRules = null, PostRenderRules? postRules = null, ICounterCreator? counterCreator = null) : base(
            SocialNetwork.Mastodon,
            threadRules ?? MastodonThreadCompositionRules,
            postRules ?? MastodonPostRenderRules,
            counterCreator)
    {
    }

    [GeneratedRegex(RegexConstants.WebAddressRegex)]
    private static partial Regex WebAddress();

    /// <summary>
    /// A web address that Mastodon links, as it leads to a domain name: 2 to 5 parts, the last of which isn't a number.
    /// </summary>
    [GeneratedRegex(@"^\w+://([\p{L}\p{N}\p{M}-]+\.){1,4}(?!\d+\b)[\p{L}\p{N}\p{M}-]+(?=[:/?#]|$)")]
    private static partial Regex LinkedAddress();

    /// <summary>
    /// A web address with one of the usual endings for private networks, eg. <c>https://printer.local</c>, which Mastodon doesn't link.
    ///
    /// NB. Mastodon links only the endings on a public list, which is too long to copy here. So this can miss an unusual one.
    /// </summary>
    [GeneratedRegex(@"^\w+://[^:/?#]+\.(local|localhost|internal|lan|home|corp|test|example|invalid|home\.arpa)(?=[:/?#]|$)", RegexOptions.IgnoreCase)]
    private static partial Regex PrivateAddress();

    /// <summary>
    /// The length of the text as Mastodon counts it, or a little more.
    ///
    /// NB. Mastodon counts an emoji as 1, but this counts most as 2 or more. So a post can end a little early.
    /// </summary>
    private static int CountLength(SocialSnippet? snippet, string text)
        => text.Length + WebAddress().Matches(text).Sum(address => CountAddress(address.Value) - address.Length);

    /// <summary>Mastodon counts the whole of an address that it doesn't link, such as <c>http://localhost:5000</c>.</summary>
    private static int CountAddress(string address)
        => LinkedAddress().IsMatch(address) && !PrivateAddress().IsMatch(address) ? AddressLength : Math.Max(AddressLength, address.Length);
}
