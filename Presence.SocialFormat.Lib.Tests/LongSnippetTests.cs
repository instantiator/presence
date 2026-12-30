using System.Diagnostics;
using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.Networks.AT;
using Presence.SocialFormat.Lib.Networks.Slack;
using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Tests.Composition.Helpers;
using Presence.SocialFormat.Lib.Thread.Composition;

namespace Presence.SocialFormat.Lib.Tests;

/// <summary>
/// Words and links that are too long for a post.
///
/// NB. The simple composer used here has 100 characters a post, of which 97 are left for the message if the post is numbered.
/// </summary>
[TestClass]
[TestCategory("Unit")]
public class LongSnippetTests
{
    private const string Address = "https://example.com/page";

    [TestMethod]
    [DataRow(96, new[] { 96 })]
    [DataRow(97, new[] { 97 })]
    [DataRow(100, new[] { 100 })]
    [DataRow(101, new[] { 97, 4 })]
    [DataRow(350, new[] { 97, 97, 97, 59 })]
    [DataRow(1000, new[] { 97, 97, 97, 97, 97, 97, 97, 97, 97, 96, 31 })]
    public void Compose_GivenALongWord_SplitsItAcrossPosts(int length, int[] expectedPieces)
    {
        var word = string.Concat(Enumerable.Range(0, length).Select(i => (char)('a' + (i % 26))));

        var posts = Compose(new SocialSnippet(word));

        Assert.AreSequenceEqual(expectedPieces, posts.Select(p => Words(p).Length).ToList());
        Assert.AreEqual(word, string.Concat(posts.Select(Words)));
    }

    [TestMethod]
    [DataRow(96, 1)]
    [DataRow(97, 1)]
    [DataRow(100, 1)]
    [DataRow(101, 2)]
    public void Compose_GivenTextAroundTheLimit_KeepsWordsWhole(int length, int expectedPosts)
    {
        var text = new string('a', length - 5) + " word";

        var posts = Compose(new SocialSnippet(text));

        Assert.HasCount(expectedPosts, posts);
        Assert.AreEqual(text, string.Join(' ', posts.Select(Words)));
    }

    [TestMethod]
    public void Compose_GivenAFirstWordThatFillsThePost_PutsTheRestInTheNext()
    {
        var word = new string('a', 97);

        var posts = Compose(new SocialSnippet(word + " more words"));

        Assert.AreSequenceEqual([word, "more words"], posts.Select(Words).ToList());
    }

    [TestMethod]
    public void Compose_GivenALongWordAfterText_StartsItInANewPost()
    {
        var word = new string('x', 150);

        var posts = Compose(new SocialSnippet("Some words"), new SocialSnippet(word), new SocialSnippet("after"));

        Assert.AreSequenceEqual(["Some words", new string('x', 97), new string('x', 53) + " after"], posts.Select(Words).ToList());
    }

    [TestMethod]
    public void Compose_GivenALongWordAndTags_LeavesRoomForTagsAndNumbers()
    {
        var word = new string('x', 500);
        SocialSnippet[] tags = [new("tag", SnippetType.Tag)];

        var thread = new ATThreadComposer().Compose(new ThreadCompositionRequest { Message = [new SocialSnippet(word)], Tags = tags });

        Assert.IsTrue(thread.Success);
        // "1. " and " #tag" leave 292, and "2. " leaves 297
        Assert.AreSequenceEqual([292, 208], thread.Posts.Select(p => Words(p).Length).ToList());
        Assert.IsTrue(thread.Posts.All(p => p.ComposeText().Length <= 300));
    }

    [TestMethod]
    [DataRow("漢")]
    [DataRow("😀")]
    [DataRow("e\u0301")]
    [DataRow("👨‍👩‍👧")]
    public void Compose_GivenTextWithoutSpaces_NeverBreaksAVisibleCharacter(string character)
    {
        var text = string.Concat(Enumerable.Repeat(character, 120));

        var posts = Compose(new SocialSnippet(text));

        Assert.IsGreaterThan(1, posts.Count);
        Assert.AreEqual(text, string.Concat(posts.Select(Words)));
        Assert.IsTrue(posts.All(p => Words(p).Length % character.Length == 0));
        Assert.IsTrue(posts.All(p => p.ComposeText().Length <= 100));
    }

    [TestMethod]
    public void Compose_GivenAWordLongerThanASlackPost_SplitsIt()
    {
        var thread = new SlackThreadComposer().Compose(new ThreadCompositionRequest { Message = [new SocialSnippet(new string('a', 4001))] });

        Assert.IsTrue(thread.Success);
        Assert.HasCount(2, thread.Posts);
        Assert.IsTrue(thread.Posts.All(p => p.ComposeText().Length <= 4000));
    }

    [TestMethod]
    public void Compose_GivenLinkTextTooLongForAPost_ShortensItAndKeepsTheLink()
    {
        var link = new SocialSnippet(string.Join(' ', Enumerable.Repeat("title", 40)), SnippetType.Link, Address);

        var shown = Compose(link).Single().Message.Single();

        Assert.AreEqual(string.Join(' ', Enumerable.Repeat("title", 16)) + "…", shown.Text);
        Assert.AreEqual(Address, shown.Reference);
        Assert.AreEqual(SnippetType.Link, shown.SnippetType);
    }

    [TestMethod]
    public void Compose_GivenAnUnresponsiveAddressTooLongForAPost_ShowsAShortenedLink()
    {
        var address = "https://example.com/" + new string('a', 200);

        var posts = Compose(new SocialSnippet("See"), new SocialSnippet(address + " for more"));

        Assert.HasCount(3, posts);
        var link = posts[1].Message.Single();
        Assert.AreEqual(SnippetType.Link, link.SnippetType);
        Assert.AreEqual(address, link.Reference);
        Assert.AreEqual(address[..96] + "…", link.Text);
        Assert.AreEqual("for more", Words(posts[2]));
    }

    [TestMethod]
    public void Compose_GivenLongLinkText_ShortensItAndShowsTheWholeAddress()
    {
        const string address = "https://example.com/guide";
        var rules = new SimpleThreadComposer().PostRules with { ShowLinkUrls = true };
        var text = string.Join(' ', Enumerable.Repeat("word", 100));

        var thread = new SimpleThreadComposer(postRules: rules)
            .Compose(new ThreadCompositionRequest { Message = [new SocialSnippet(text, SnippetType.Link, address)] });

        Assert.IsTrue(thread.Success, thread.ExceptionMessage);
        var post = thread.Posts.Single().ComposeText();
        Assert.StartsWith("word word", post);
        Assert.EndsWith($"{rules.TruncationMark} ({address})", post);
        Assert.IsLessThanOrEqualTo(rules.MaxLength, post.Length);
    }

    [TestMethod]
    [DataRow(SnippetType.Link)]
    [DataRow(SnippetType.Text)]
    public void Compose_GivenAnAddressTooLongToShow_ReportsAnError(SnippetType type)
    {
        var address = "https://example.com/" + new string('a', 200);
        var rules = new SimpleThreadComposer().PostRules with { ShowLinkUrls = true };

        var thread = new SimpleThreadComposer(postRules: rules)
            .Compose(new ThreadCompositionRequest { Message = [new SocialSnippet(address, type, address)] });

        Assert.IsFalse(thread.Success);
        Assert.AreEqual("Snippet too large for blank post, cannot resize", thread.ExceptionMessage);
        Assert.IsEmpty(thread.Posts);
    }

    [TestMethod]
    public void Compose_GivenACharacterLargerThanAPost_ReportsAnError()
    {
        var accented = "e" + new string('\u0301', 200);

        var thread = TestThreadComposer.Simple().Compose(new ThreadCompositionRequest { Message = [new SocialSnippet(accented)] });

        Assert.IsFalse(thread.Success);
        Assert.IsEmpty(thread.Posts);
    }

    [TestMethod]
    public void Compose_ForOneNetwork_LeavesSnippetsUnchangedForTheNext()
    {
        var title = string.Join(' ', Enumerable.Repeat("title", 100));
        SocialSnippetImage image = new() { Src = "https://example.com/picture.png", Alt = "Picture" };
        var link = new SocialSnippet(title, SnippetType.Link, Address, [image]);
        var request = new ThreadCompositionRequest { Message = [link] };

        var at = new ATThreadComposer().Compose(request);
        var slack = new SlackThreadComposer().Compose(request);

        Assert.EndsWith("…", at.Posts.Single().ComposeText());
        Assert.AreEqual(title, slack.Posts.Single().ComposeText());
        Assert.HasCount(1, at.Posts.Single().Images);
        Assert.HasCount(1, slack.Posts.Single().Images);
    }

    [TestMethod]
    public void Compose_GivenALinkWithNoRoomForItsFullStop_MovesBothToTheNextPost()
    {
        var posts = Compose(
            new SocialSnippet(new string('a', 91)),
            new SocialSnippet("title", SnippetType.Link, Address),
            new SocialSnippet(".") { NoSpaceBefore = true },
            new SocialSnippet("Next"));

        Assert.HasCount(2, posts);
        Assert.StartsWith("title. Next", posts[1].ComposeText());
    }

    [TestMethod]
    public void Truncate_KeepsTheSnippetJoinedToTheOneBefore()
    {
        var link = new SocialSnippet("a long title", SnippetType.Link, Address) { NoSpaceBefore = true };

        Assert.IsTrue(link.Truncate(8, new SimpleThreadComposer().PostRules).NoSpaceBefore);
    }

    [TestMethod]
    public void Truncate_GivenAFirstWordThatIsTooLong_ShortensIt()
    {
        var snippet = new SocialSnippet(new string('a', 50) + " more");

        var truncated = snippet.Truncate(10, new SimpleThreadComposer().PostRules);

        Assert.AreEqual(new string('a', 9) + "…", truncated.Text);
    }

    [TestMethod]
    [DataRow(10, 1)]
    [DataRow(11, 2)]
    public void Compose_GivenJoinedSnippets_FillsThePostExactly(int joined, int expectedPosts)
    {
        SocialSnippet[] message = [new(new string('a', 90)), .. Enumerable.Range(0, joined).Select(_ => new SocialSnippet("!") { NoSpaceBefore = true })];

        Assert.HasCount(expectedPosts, Compose(message));
    }

    [TestMethod]
    public void Compose_WithoutSpaces_FitsWordsThatWouldOtherwiseBeTooLong()
    {
        var rules = SimpleThreadComposer.SimplePostRenderRules with { MaxLength = 17, WordSpace = string.Empty };
        var message = new SocialSnippet("one two three four");

        var thread = new SimpleThreadComposer(postRules: rules).Compose(new ThreadCompositionRequest { Message = [message] });

        Assert.AreSequenceEqual(["onetwothreefour"], thread.Posts.Select(p => p.ComposeText()));
    }

    /// <summary>
    /// Compares composing 1,000 words 10 times with composing 10,000 words once, as the speed of the machine then doesn't matter.
    /// They take about as long as each other, but the second takes up to 10 times longer if the time grows with the square of the number of words.
    ///
    /// NB. This doesn't test how the time grows with the number of posts, as there are always two.
    /// </summary>
    [TestMethod]
    [DataRow(true, DisplayName = "A snippet for each word")]
    [DataRow(false, DisplayName = "One long snippet")]
    [Timeout(60_000, CooperativeCancellation = false)] // usually takes well under a second, but this stops a fault from taking minutes
    public void Compose_GivenMoreWords_TakesTimeInProportion(bool snippetForEachWord)
    {
        // a busy machine interrupts longer work more often, so what's compared should take about as long, and at about the same time
        var runs = Enumerable.Range(0, 5)
            .Select(_ => (Few: ComposeWords(1_000, snippetForEachWord, times: 10), Many: ComposeWords(10_000, snippetForEachWord)))
            .ToList();

        // the quickest of a few runs is the one that other work on the machine disturbed least
        Assert.IsLessThan(4, runs.Min(run => run.Many) / runs.Min(run => run.Few));
    }

    /// <summary>Composes the words into two posts, however many there are, so that long posts are tested too.</summary>
    /// <returns>The time it took, for all the times it was done.</returns>
    private static TimeSpan ComposeWords(int words, bool snippetForEachWord, int times = 1)
    {
        var text = Enumerable.Repeat("word", words).ToList();
        var message = snippetForEachWord ? text.Select(word => new SocialSnippet(word)).ToList() : [new SocialSnippet(string.Join(' ', text))];
        var rules = SlackThreadComposer.SlackPostRenderRules with { MaxLength = words * 3 };
        var composer = new SlackThreadComposer(postRules: rules);

        var timer = Stopwatch.StartNew();
        var threads = Enumerable.Range(0, times).Select(_ => composer.Compose(new ThreadCompositionRequest { Message = message })).ToList();
        timer.Stop();

        foreach (var thread in threads)
        {
            Assert.IsTrue(thread.Success, thread.ExceptionMessage);
            Assert.HasCount(2, thread.Posts);
            Assert.AreEqual(words, thread.Posts.Sum(p => Words(p).Split(' ').Length));
        }
        return timer.Elapsed;
    }

    private static List<CommonPost> Compose(params SocialSnippet[] message)
    {
        var composer = TestThreadComposer.Simple();
        var thread = composer.Compose(new ThreadCompositionRequest { Message = message });
        Assert.IsTrue(thread.Success, thread.ExceptionMessage);
        Assert.IsTrue(thread.Posts.All(p => p.ComposeText().Length <= composer.PostRules.MaxLength));
        return thread.Posts.ToList();
    }

    /// <summary>The message of a post, without its number.</summary>
    private static string Words(CommonPost post) => string.Join(' ', post.Message.Select(s => s.Text));
}
