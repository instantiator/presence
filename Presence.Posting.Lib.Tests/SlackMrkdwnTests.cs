using Presence.Posting.Lib.Connections.Slack;
using Presence.SocialFormat.Lib.Networks.Slack;
using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.IO.Text;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Tests;

[TestClass]
[TestCategory("Unit")]
public class SlackMrkdwnTests
{
    private static CommonPost CreatePost(params SocialSnippet[] message)
        => new(0, SlackThreadComposer.SlackPostRenderRules) { Message = message };

    private static SocialSnippet Link(string text, string? url) => new(text, SnippetType.Link, url);

    [TestMethod]
    public void Link_KeepsItsUrl_AndTheSpacesAroundIt()
    {
        var post = CreatePost(new("Read"), Link("the guide", "https://example.com/guide"), new("today"));

        Assert.AreEqual("Read <https://example.com/guide|the guide> today", SlackMrkdwn.Compose(post));
    }

    [TestMethod]
    public void Link_KeepsThePunctuationAroundIt()
    {
        var post = CreatePost(new MarkdownFormatParser().ToRequest("See ([a](https://example.com/1),[b](https://example.com/2)).").Message.ToArray());

        Assert.AreEqual("See (<https://example.com/1|a>,<https://example.com/2|b>).", SlackMrkdwn.Compose(post));
    }

    [TestMethod]
    public void SeveralLinks_AreEachWritten()
    {
        var post = CreatePost(Link("one", "https://example.com/1"), Link("https://example.com/2", "https://example.com/2"));

        Assert.AreEqual("<https://example.com/1|one> <https://example.com/2|https://example.com/2>", SlackMrkdwn.Compose(post));
    }

    [TestMethod]
    public void PostWithoutLinks_IsUnchanged()
    {
        var post = CreatePost(new("*bold* _italic_ ~struck~ `code` | 'quoted' \"twice\""), new("#tag", SnippetType.Tag));

        Assert.AreEqual(post.ComposeText(), SlackMrkdwn.Compose(post));
    }

    [TestMethod]
    public void ControlCharacters_AreEscaped_InTextAndLinkText()
    {
        var post = CreatePost(new("a < b & c > d &amp;"), Link("<R&D>", "https://example.com"));

        Assert.AreEqual("a &lt; b &amp; c &gt; d &amp;amp; <https://example.com|&lt;R&amp;D&gt;>", SlackMrkdwn.Compose(post));
    }

    [TestMethod]
    public void Url_CannotBreakTheLink()
    {
        var post = CreatePost(Link("search", "https://example.com/a b?q=<x>|y&page=2"));

        Assert.AreEqual("<https://example.com/a%20b?q=%3Cx%3E%7Cy&amp;page=2|search>", SlackMrkdwn.Compose(post));
    }

    [TestMethod]
    public void PrefixAndSuffix_KeepTheirOrder()
    {
        var post = CreatePost(new("Hello"), Link("world", "https://example.com"));
        post.Prefix = [new("🧵 1", SnippetType.Counter)];
        post.Suffix = [new("2", SnippetType.Counter), new("presence", SnippetType.Tag)];

        Assert.AreEqual("🧵 1 Hello <https://example.com|world> 2 #presence", SlackMrkdwn.Compose(post));
    }

    [TestMethod]
    [DataRow("text", null)]
    [DataRow("text", " ")]
    [DataRow("", "https://example.com")]
    public void Link_WithoutUrlOrText_IsRejected(string text, string? url)
        => Assert.Throws<Exception>(() => SlackMrkdwn.Compose(CreatePost(Link(text, url))));

    [TestMethod]
    [DataRow(SnippetType.Link)]
    [DataRow(SnippetType.Text)]
    public void ComposedThread_WithATooLongLinkOrAddress_SendsAShortenedLink(SnippetType type)
    {
        var address = "https://example.com/" + new string('a', 100);
        var composer = new SlackThreadComposer(postRules: SlackThreadComposer.SlackPostRenderRules with { MaxLength = 50 });

        var thread = composer.Compose(new ThreadCompositionRequest { Message = [new SocialSnippet(address, type, address)] });

        var sent = SlackMrkdwn.Compose(thread.Posts.Single());
        Assert.StartsWith($"<{address}|https://example.com/", sent);
        Assert.EndsWith("…>", sent);
    }
}
