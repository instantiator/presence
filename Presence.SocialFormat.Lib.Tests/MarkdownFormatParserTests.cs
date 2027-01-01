using System.Text.Json;
using Presence.SocialFormat.Lib.IO.Text;
using Presence.SocialFormat.Lib.Networks.Slack;
using Presence.SocialFormat.Lib.Post;

namespace Presence.SocialFormat.Lib.Tests;

[TestClass]
[TestCategory("Unit")]
public class MarkdownFormatParserTests
{
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true };

    [TestMethod]
    public void MarkdownFormatParser_CanReadCombinedContent()
    {
        var content = @"Some text goes here.
[This is a link](https://instantiator.dev) ![This is an image](https://instantiator.dev/lewis/profile.jpg)

Some more text - after a break. #TagOne #Tag2

Another break, and now another link [ICGames](https://icgames.net/)";

        var parser = new MarkdownFormatParser();
        var request = parser.ToRequest(content);

        Assert.AreEqual(22, request.Message.Count());
        Assert.AreEqual(2, request.Message.Count(s => s.SnippetType == SnippetType.Break), JsonSerializer.Serialize(request, Indented));
        Assert.AreEqual(2, request.Message.Count(s => s.SnippetType == SnippetType.Link), JsonSerializer.Serialize(request, Indented));
        Assert.AreEqual(1, request.Message.Count(s => s.SnippetType == SnippetType.Image), JsonSerializer.Serialize(request, Indented));
        Assert.AreEqual(2, request.Tags.Count(), JsonSerializer.Serialize(request, Indented));

        Assert.AreEqual("This is a link", request.Message.First(s => s.SnippetType == SnippetType.Link).Text);
        Assert.AreEqual("https://instantiator.dev", request.Message.First(s => s.SnippetType == SnippetType.Link).Reference);

        Assert.AreEqual("This is an image", request.Message.First(s => s.SnippetType == SnippetType.Image).Text);
        Assert.AreEqual("https://instantiator.dev/lewis/profile.jpg", request.Message.First(s => s.SnippetType == SnippetType.Image).Reference);

        Assert.AreEqual("ICGames", request.Message.Last(s => s.SnippetType == SnippetType.Link).Text);
        Assert.AreEqual("https://icgames.net/", request.Message.Last(s => s.SnippetType == SnippetType.Link).Reference);

        Assert.AreEqual("TagOne", request.Tags.First().Text);
        Assert.AreEqual("Tag2", request.Tags.Last().Text);
    }

    [TestMethod]
    public void SampleData_SimpleThread_md_Exists()
    {
        Assert.IsTrue(File.Exists("SampleData/SimpleThread.md"));
    }

    [TestMethod]
    public void MarkdownFormatParser_CanReadSampleThread()
    {
        var parser = new MarkdownFormatParser();
        var content = File.ReadAllText("SampleData/SimpleThread.md");
        var request = parser.ToRequest(content);

        Assert.AreEqual(27, request.Message.Count());
        Assert.AreEqual(2, request.Message.Count(s => s.SnippetType == SnippetType.Link));
        Assert.AreEqual(1, request.Message.Count(s => s.SnippetType == SnippetType.Image));
        Assert.AreEqual(5, request.Tags.Count(s => s.SnippetType == SnippetType.Tag));
    }

    [TestMethod]
    public void Result_IsReadOnce()
    {
        var request = new MarkdownFormatParser().ToRequest("word #tag");

        Assert.AreSame(request.Message.Single(), request.Message.Single());
        Assert.AreSame(request.Tags.Single(), request.Tags.Single());
    }

    /// <summary>Each link is shown as <c>&lt;text|address&gt;</c>.</summary>
    [TestMethod]
    [DataRow("[a](http://x.test/1).", "<a|http://x.test/1>.")]
    [DataRow("[a](http://x.test/1),[b](http://x.test/2)", "<a|http://x.test/1>,<b|http://x.test/2>")]
    [DataRow("See ([a](http://x.test/1)) now", "See (<a|http://x.test/1>) now")]
    [DataRow("\"[two words](http://x.test/1)\"", "\"<two words|http://x.test/1>\"")]
    [DataRow("See http://x.test/1.", "See <http://x.test/1|http://x.test/1>.")]
    [DataRow("(http://x.test/a_(b)),", "(<http://x.test/a_(b)|http://x.test/a_(b)>),")]
    [DataRow("HTTPS://x.test/what?q=1 ok", "<HTTPS://x.test/what?q=1|HTTPS://x.test/what?q=1> ok")]
    [DataRow("[a](nothing) ![b c](nothing).", "[a](nothing) ![b c](nothing).")]
    [DataRow("/etc/hosts ftp://x.test http:// a, b (c).", "/etc/hosts ftp://x.test http:// a, b (c).")]
    public void LinksAndPunctuation_AreKeptAsWritten(string markdown, string expected)
    {
        var post = new CommonPost(0, CommonPostTests.SimpleRules) { Message = new MarkdownFormatParser().ToRequest(markdown).Message };

        var shown = post.Compose().Select(part => part.Snippet?.SnippetType == SnippetType.Link ? $"<{part.Text}|{part.Snippet.Reference}>" : part.Text);

        Assert.AreEqual(expected, string.Concat(shown));
    }

    [TestMethod]
    [DataRow("Read [a](http://x.test/1)#one and [b](http://x.test/2)#two")]
    [DataRow("Read [a](http://x.test/1) and [b](http://x.test/2)#one#two")]
    [DataRow("#one Read [a](http://x.test/1) and [b](http://x.test/2)#two")]
    public void Tags_AlwaysHaveASpaceBetweenThem(string markdown)
    {
        var thread = new SlackThreadComposer().Compose(new MarkdownFormatParser().ToRequest(markdown));

        Assert.AreEqual("Read a and b #one #two", thread.Posts.Single().ComposeText());
    }

    [TestMethod]
    [DataRow("![picture](https://example.com/picture)", SnippetType.Image, "picture")]
    [DataRow("#café", SnippetType.Tag, "café")]
    [DataRow("#日本語", SnippetType.Tag, "日本語")]
    [DataRow("#हिन्दी", SnippetType.Tag, "हिन्दी")]
    [DataRow("#বাংলা", SnippetType.Tag, "বাংলা")]
    [DataRow("#தமிழ்", SnippetType.Tag, "தமிழ்")]
    [DataRow("#می\u200cخواهم", SnippetType.Tag, "می\u200cخواهم")]
    [DataRow("#open-source_2", SnippetType.Tag, "open-source_2")]
    public void SingleSnippet_IsRecognised(string markdown, SnippetType expectedType, string expectedText)
    {
        var request = new MarkdownFormatParser().ToRequest(markdown);

        var snippet = request.Message.Concat(request.Tags).Single();
        Assert.AreEqual(expectedType, snippet.SnippetType);
        Assert.AreEqual(expectedText, snippet.Text);
    }
}
