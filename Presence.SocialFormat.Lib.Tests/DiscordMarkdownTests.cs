using Presence.SocialFormat.Lib.IO.Text;
using Presence.SocialFormat.Lib.Networks.Discord;
using Presence.SocialFormat.Lib.Post;

namespace Presence.SocialFormat.Lib.Tests;

[TestClass]
[TestCategory("Unit")]
public class DiscordMarkdownTests
{
    private static string Compose(params SocialSnippet[] message)
        => DiscordMarkdown.Compose(new CommonPost(0, DiscordThreadComposer.DiscordPostRenderRules) { Message = message });

    private static SocialSnippet Link(string text, string? address) => new(text, SnippetType.Link, address);

    [TestMethod]
    public void Link_KeepsItsAddress_AndThePunctuationAroundIt()
    {
        const string text = "See ([a](https://example.com/1), [b](https://example.com/2)).";

        Assert.AreEqual(text, Compose(new MarkdownFormatParser().ToRequest(text).Message.ToArray()));
    }

    [TestMethod]
    public void LinkText_CannotEndTheLink()
        => Assert.AreEqual(@"[a \[b\] \\ c](https://example.com)", Compose(Link(@"a [b] \ c", "https://example.com")));

    [TestMethod]
    public void Address_CannotEndTheLink()
        => Assert.AreEqual("[text](https://example.com/a%20%28b%29?c=%3Cd%3E)", Compose(Link("text", "https://example.com/a (b)?c=<d>")));

    [TestMethod]
    public void BareAddress_IsLeftForDiscordToLink()
        => Assert.AreEqual("See https://example.com/a_(b)", Compose(new("See"), Link("https://example.com/a_(b)", "https://example.com/a_(b)")));

    [TestMethod]
    public void Formatting_IsUnchanged()
    {
        const string text = "**bold** *italic* ~~struck~~ `code` a < b & c [d]";

        Assert.AreEqual($"{text} #tag", Compose(new(text), new("tag", SnippetType.Tag)));
    }

    [TestMethod]
    [DataRow("text", null)]
    [DataRow("text", " ")]
    [DataRow("", "https://example.com")]
    public void Link_WithoutAddressOrText_IsRejected(string text, string? address)
        => Assert.Throws<ArgumentException>(() => Compose(Link(text, address)));
}
