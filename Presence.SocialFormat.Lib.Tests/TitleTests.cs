using Presence.SocialFormat.Lib.IO.Text;
using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Networks.Discord;
using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Thread.Builder;

namespace Presence.SocialFormat.Lib.Tests;

/// <summary>Where a thread's title comes from, for networks that need one.</summary>
[TestClass]
[TestCategory("Unit")]
public class TitleTests
{
    private const string FrontMatter = "---\ntitle: From front matter\n---\n";

    /// <summary>Formats markdown as the tool does, and returns its posts.</summary>
    private static List<CommonPost> Format(string markdown)
    {
        var thread = new ThreadBuilder(SocialNetwork.DiscordWebhook).WithRequest(new MarkdownFormatParser().ToRequest(markdown)).Build().Threads.Single().Value;
        Assert.IsTrue(thread.Success, thread.ExceptionMessage);
        return thread.Posts.ToList();
    }

    [TestMethod]
    [DataRow(FrontMatter + "# From a heading\n\nText.", "From front matter")]
    [DataRow("---\ntitle:  \n---\n# From a heading\n\nText.", "From a heading")]
    [DataRow("---\ntags: [a]\n---\n\n# From a heading\nText.", "From a heading")]
    [DataRow("\n# Read [the guide](https://example.com) \r\nText.", "Read the guide")]
    [DataRow("#\n\nText.", "#")]
    [DataRow("#heading First. Second.", "First.")]
    [DataRow("## Smaller heading\n\nText.", "## Smaller heading")]
    [DataRow("Text first.\n# Heading", "Text first.")]
    public void Title_ComesFromTheFirstPlaceThatHasOne(string markdown, string expected)
        => Assert.AreEqual(expected, Format(markdown)[0].Title);

    [TestMethod]
    [DataRow("title: \"Version 2: it's out\"", "Version 2: it's out")]
    [DataRow("title: 'Version 2'", "Version 2")]
    [DataRow("title: 'Tis out", "'Tis out")]
    [DataRow("title: > 100 downloads\ntags:\n  - news", "> 100 downloads")]
    [DataRow("Title: Version 2\r", "Version 2")]
    [DataRow("subtitle: Not this\nmeta:\n  title: Nor this\ntitle: Version 2\ndate: 2026-12-30", "Version 2")]
    public void FrontMatterTitle_IsRead(string frontMatter, string expected)
        => Assert.AreEqual(expected, new MarkdownFormatParser().ToRequest($"---\n{frontMatter}\n---\nText.").Title);

    [TestMethod]
    [DataRow("title: >\n  Version 2\n  is out")]
    [DataRow("title: |-\r\n  Version 2\r")]
    [DataRow("date: 2026-12-30\ntitle: >")]
    [DataRow("title: Version 2\n  is out")]
    [DataRow("title:\n  Version 2")]
    public void FrontMatterTitle_OnSeveralLines_IsAnError(string frontMatter)
    {
        var error = Assert.ThrowsExactly<FormatException>(() => new MarkdownFormatParser().ToRequest($"---\n{frontMatter}\n---\nText."));

        Assert.Contains("has to be on one line", error.Message);
    }

    [TestMethod]
    [DataRow(FrontMatter + "\nHello there.")]
    [DataRow("---\r\ndate: 2026-12-30\r\n\r\ntags: x\r\n---\r\nHello there.")]
    [DataRow("---\n---\nHello there.")]
    [DataRow("\uFEFF" + FrontMatter + "Hello there.")]
    public void FrontMatter_IsNotPosted(string markdown)
        => Assert.AreEqual("Hello there.", Format(markdown).Single().ComposeText());

    [TestMethod]
    [DataRow("--- title: x ---", "--- title: x ---")]
    [DataRow("---\ntitle: x", "--- title: x")]
    [DataRow("Hello\n---\ntitle: x\n---", "Hello --- title: x ---")]
    public void AnythingElseWithDashes_IsStillPosted(string markdown, string expected)
        => Assert.AreEqual(expected, Format(markdown).Single().ComposeText());

    [TestMethod]
    public void HeadingUsedAsTheTitle_StaysInTheText()
    {
        var posts = Format("# Version 2 is out\n\nIt's faster.");

        Assert.AreSequenceEqual(["# Version 2 is out /1", "It's faster. /2"], posts.Select(post => post.ComposeText()));
        Assert.AreSequenceEqual(["Version 2 is out", null], posts.Select(post => post.Title));
    }

    [TestMethod]
    [DataRow("Version 0.4.0 is out! Read on.", "Version 0.4.0 is out!")]
    [DataRow("He said \"stop.\" Then left.", "He said \"stop.\"")]
    [DataRow("Read [the guide](https://example.com/a.b). It's new.", "Read the guide.")]
    [DataRow("新しい版です。速いです。", "新しい版です。")]
    [DataRow("No full stop\n\nSecond post", "No full stop")]
    [DataRow("![A blue icon](https://example.com/icon.png)\n\nText.", "A blue icon")]
    [DataRow("#Presence", "#Presence")]
    public void WithNoTitle_TheFirstSentenceIsUsed(string markdown, string expected)
        => Assert.AreEqual(expected, Format(markdown)[0].Title);

    [TestMethod]
    [DataRow("Given", "Given")]
    [DataRow(" ", "Hello.")]
    public void Builder_UsesTheTitleItIsGiven_UnlessItIsBlank(string title, string expected)
    {
        var response = new ThreadBuilder(SocialNetwork.AT).WithMessage(new("Hello. Goodbye.")).WithTitle(title).Build();

        Assert.AreEqual(expected, response.Threads[SocialNetwork.AT].Posts.Single().Title);
    }

    [TestMethod]
    [DataRow(20, 99)]
    [DataRow(25, 100)]
    public void DiscordTitle_IsCutAtAWholeWord_OnlyIfTooLong(int words, int expectedLength)
    {
        var post = new CommonPost(0, DiscordThreadComposer.DiscordPostRenderRules) { Title = string.Join(' ', Enumerable.Repeat("word", words)) };

        var title = DiscordMarkdown.ComposeTitle(post);

        Assert.AreEqual(words == 20 ? post.Title : string.Join(' ', Enumerable.Repeat("word", 20)) + "…", title);
        Assert.HasCount(expectedLength, title);
    }
}
