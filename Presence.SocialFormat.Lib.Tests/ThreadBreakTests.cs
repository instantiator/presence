using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.IO.Text;
using Presence.SocialFormat.Lib.Networks.AT;
using Presence.SocialFormat.Lib.Post;

namespace Presence.SocialFormat.Lib.Tests;

[TestClass]
[TestCategory("Unit")]
public class ThreadBreakTests
{
    [TestMethod]
    [DataRow("Hello world")]
    [DataRow("Hello world\n")]
    [DataRow("Hello world\n\n\n\n")]
    [DataRow("\n\nHello world\n")]
    public void Compose_GivenBreaksAroundASinglePost_ComposesItWithoutANumber(string markdown)
    {
        Assert.AreSequenceEqual(["Hello world"], ComposeMarkdown(markdown));
    }

    [TestMethod]
    public void Compose_GivenBreaksInARow_NumbersPostsWithoutGaps()
    {
        var posts = ComposeMarkdown("\nFirst #tag\n\n\n\nSecond\n\nThird\n\n");

        Assert.AreSequenceEqual(["1. First #tag", "2. Second", "3. Third"], posts);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("\n\n\n")]
    public void Compose_GivenOnlyBreaks_ComposesNoPosts(string markdown)
    {
        Assert.IsEmpty(ComposeMarkdown(markdown));
    }

    [TestMethod]
    [DataRow("#one #two")]
    [DataRow("\n#one #two\n\n")]
    public void Compose_GivenOnlyTags_ComposesOnePost(string markdown)
    {
        Assert.AreSequenceEqual(["#one #two"], ComposeMarkdown(markdown).Select(p => p.Trim()).ToList());
    }

    [TestMethod]
    public void Compose_GivenABreakAfterAnImage_KeepsTheImageInItsOwnPost()
    {
        SocialSnippet[] message =
        [
            new("Picture", SnippetType.Image, "https://example.com/picture.png"),
            new() { SnippetType = SnippetType.Break },
            new("Words"),
        ];

        var thread = new ATThreadComposer().Compose(new ThreadCompositionRequest { Message = message });

        Assert.AreSequenceEqual(["1.", "2. Words"], thread.Posts.Select(p => p.ComposeText().Trim()).ToList());
        Assert.HasCount(1, thread.Posts.First().Images);
    }

    private static List<string> ComposeMarkdown(string markdown)
    {
        var thread = new ATThreadComposer().Compose(new MarkdownFormatParser().ToRequest(markdown));
        Assert.IsTrue(thread.Success);
        return thread.Posts.Select(p => p.ComposeText()).ToList();
    }
}
