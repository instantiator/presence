using System.Text.RegularExpressions;
using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Thread.Composition;

namespace Presence.SocialFormat.Lib.Tests;

/// <summary>
/// Networks that don't count plain characters.
///
/// NB. Unless a test says otherwise, <c>&amp;</c> counts as 5 here, and a link's address adds 20 to its text. A post holds 100.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public partial class CountLengthTests
{
    private const string Address = "https://example.com/page";

    [GeneratedRegex(@"https?://\S+")]
    private static partial Regex WebAddress();

    private static int CountLength(SocialSnippet? snippet, string text) =>
        text.Length + (4 * text.Count(c => c == '&')) + (snippet?.SnippetType == SnippetType.Link ? 20 : 0);

    private static ComposedThread ComposeCounting(Func<SocialSnippet?, string, int>? countLength, params SocialSnippet[] message)
    {
        var rules = SimpleThreadComposer.SimplePostRenderRules with { CountLength = countLength };
        return new SimpleThreadComposer(SocialNetwork.Console, postRules: rules).Compose(new ThreadCompositionRequest { Message = message });
    }

    /// <summary>Composes with this class's rule, and checks that every post is within the limit.</summary>
    private static List<CommonPost> Compose(params SocialSnippet[] message)
    {
        var thread = ComposeCounting(CountLength, message);
        Assert.IsTrue(thread.Success, thread.ExceptionMessage);
        Assert.IsTrue(thread.Posts.All(p => p.Length <= 100));
        return thread.Posts.ToList();
    }

    private static string Message(CommonPost post) => string.Join(' ', post.Message.Select(s => s.Text));

    [TestMethod]
    [DataRow("a & b & ", " ")]
    [DataRow("&&&&&", "")]
    public void Compose_CountsTextAsTheNetworkDoes(string part, string join)
    {
        var text = string.Concat(Enumerable.Repeat(part, 10)).Trim();

        var posts = Compose(new SocialSnippet(text));

        // in plain characters, either would fit a single post
        Assert.IsGreaterThan(1, posts.Count);
        Assert.AreEqual(text, string.Join(join, posts.Select(Message)));
    }

    [TestMethod]
    public void Compose_CountsALinksExtraLengthOnce()
    {
        var text = string.Join(' ', Enumerable.Repeat("word", 30));

        var post = Compose(new SocialSnippet(text, SnippetType.Link, Address)).Single();

        // the address leaves 80 for the text: 16 words, their spaces, and the truncation mark
        Assert.AreEqual(string.Join(' ', Enumerable.Repeat("word", 16)) + "…", Message(post));
        Assert.AreEqual(100, post.Length);
    }

    [TestMethod]
    public void Compose_GivenALinkThatCannotFit_ReportsAnError()
    {
        var thread = ComposeCounting((snippet, text) => text.Length + (snippet?.Reference?.Length ?? 0),
            new SocialSnippet("guide", SnippetType.Link, $"{Address}/{new string('a', 100)}"));

        Assert.IsFalse(thread.Success);
        Assert.Contains("too large", thread.ExceptionMessage!);
    }

    [TestMethod]
    public void Compose_GivenJoinedSnippets_CountsEach()
    {
        var posts = Compose(new(new string('a', 70)), new("guide", SnippetType.Link, Address), new(".") { NoSpaceBefore = true });

        Assert.AreEqual(70 + 1 + 25 + 1, posts.Single().Length);

        // now the link fits by itself, but its full stop doesn't
        posts = Compose(new(new string('a', 74)), new("guide", SnippetType.Link, Address), new(".") { NoSpaceBefore = true });

        Assert.AreSequenceEqual([$"1. {new string('a', 74)}", "2. guide."], posts.Select(p => p.ComposeText()));
    }

    [TestMethod]
    public void Compose_WithoutARule_CountsCharacters()
    {
        var post = ComposeCounting(null, new(new string('&', 94)), new("guide", SnippetType.Link, Address)).Posts.Single();

        Assert.AreEqual(100, post.Length);
    }

    [TestMethod]
    [DataRow("https://a.uk", 1)]
    [DataRow("https://example.com/a/much/longer/address/than/that", 1)]
    [DataRow("a word that is longer", 2)]
    public void Compose_CanCountEveryAddressAsTheSameLength(string text, int expectedPosts)
    {
        // as Mastodon does, but with a shorter length
        static int Count(SocialSnippet? snippet, string text) => WebAddress().Replace(text, new string('x', 15)).Length;

        var thread = ComposeCounting(Count, new(new string('a', 84)), new(text));

        Assert.HasCount(expectedPosts, thread.Posts);
    }
}
