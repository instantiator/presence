using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.IO.Text;
using Presence.SocialFormat.Lib.Networks.Mastodon;
using Presence.SocialFormat.Lib.Post;

namespace Presence.SocialFormat.Lib.Tests;

[TestClass]
[TestCategory("Unit")]
public class MastodonThreadComposerTests
{
    /// <summary>Mastodon counts a web address that it links as this many characters.</summary>
    private const int AddressLength = 23;

    private static List<CommonPost> Compose(ThreadCompositionRequest request)
    {
        var thread = new MastodonThreadComposer().Compose(request);
        Assert.IsTrue(thread.Success, thread.ExceptionMessage);
        Assert.IsTrue(thread.Posts.All(post => post.Length <= 500));
        return thread.Posts.ToList();
    }

    private static List<CommonPost> Compose(params SocialSnippet[] message) => Compose(new ThreadCompositionRequest { Message = message });

    private static SocialSnippet Link(string text, string address) => new(text, SnippetType.Link, address);

    [TestMethod]
    [DataRow("Read the [guide](https://example.com/a).", "Read the guide (https://example.com/a).")]
    [DataRow("See https://example.com/a.", "See https://example.com/a.")]
    [DataRow("It's easy (see [the guide](https://example.com/a)).", "It's easy (see the guide (https://example.com/a)).")]
    [DataRow("[Presence](https://example.com/a_(b))", "Presence (https://example.com/a_(b))")]
    public void Link_ShowsItsTextAndAddress(string markdown, string expected)
        => Assert.AreEqual(expected, Compose(new MarkdownFormatParser().ToRequest(markdown)).Single().ComposeText());

    [TestMethod]
    [DataRow("https://a.uk")]
    [DataRow("https://example.com/a/much/longer/address?with=parameters&more=parameters")]
    [DataRow("https://my-site.example.co.uk:8443/a/much/longer/address")]
    [DataRow("https://münchen.de/a/much/longer/address")]
    [DataRow("https://example.com?much=longer&with=parameters")]
    [DataRow("https://printer.local.example.com/a/much/longer/address")]
    [DataRow("https://example.homes/a/much/longer/address")]
    public void Address_CountsAs23(string address)
    {
        // a space, and "link ()" around the address
        var text = new string('a', 500 - AddressLength - 8);

        Assert.HasCount(1, Compose(new(text), Link("link", address)));
        Assert.HasCount(2, Compose(new(text + "a"), Link("link", address)));
    }

    /// <summary>Mastodon doesn't make links of these, so it counts them like any other text.</summary>
    [TestMethod]
    [DataRow("http://localhost:5000/swagger/index.html")]
    [DataRow("http://192.168.1.10:8080/admin/settings")]
    [DataRow("https://my_site.example.com/a/much/longer/address")]
    [DataRow("https://printer.local/a/much/longer/address")]
    [DataRow("https://WIKI.Corp:8443/a/much/longer/address")]
    [DataRow("https://nas.home.arpa?a=much&longer=address")]
    public void Address_ThatMastodonDoesNotLink_CountsInFull(string address)
    {
        // a space, and "link ()" around the address
        var text = new string('a', 500 - address.Length - 8);

        Assert.HasCount(1, Compose(new(text), Link("link", address)));
        Assert.HasCount(2, Compose(new(text + "a"), Link("link", address)));
    }

    [TestMethod]
    public void LongThread_StaysWithinTheLimit_AsMastodonCounts()
    {
        SocialSnippet[] part = [new("Some words, then"), Link("a link", "https://a.uk"), new(".") { NoSpaceBefore = true }];

        var posts = Compose(Enumerable.Repeat(part, 100).SelectMany(p => p).ToArray());

        Assert.IsGreaterThan(5, posts.Count);
        foreach (var text in posts.Select(post => post.ComposeText()))
        {
            Assert.IsLessThanOrEqualTo(500, text.Replace("https://a.uk", new string('x', AddressLength)).Length);
        }
        Assert.AreEqual(100, posts.Sum(post => post.Message.Count(s => s.SnippetType == SnippetType.Link)));
    }

    [TestMethod]
    public void LongLinkText_IsShortened_AndTheAddressKept()
    {
        var post = Compose(Link(string.Join(' ', Enumerable.Repeat("word", 200)), "https://example.com/a")).Single();

        Assert.EndsWith("word… (https://example.com/a)", post.ComposeText());
        Assert.IsGreaterThan(490, post.Length);
    }

    [TestMethod]
    [DataRow(SnippetType.Link)]
    [DataRow(SnippetType.Text)]
    public void AddressOver500Characters_StillFits(SnippetType type)
    {
        var address = "https://example.com/" + new string('a', 600);

        Assert.AreEqual(address, Compose(new SocialSnippet(address, type, address)).Single().ComposeText());
    }

    [TestMethod]
    public void Tags_AreOnTheirOwnLine_InTheFirstPostOnly()
    {
        var posts = Compose(new ThreadCompositionRequest
        {
            Message = [new("first"), new() { SnippetType = SnippetType.Break }, new("second")],
            Tags = [new("one", SnippetType.Tag), new("two", SnippetType.Tag)]
        });

        Assert.EndsWith("first\n\n#one #two", posts[0].ComposeText());
        Assert.EndsWith("second", posts[1].ComposeText());
    }

    [TestMethod]
    public void FiveImages_ContinueInTheNextPost()
    {
        var images = Enumerable.Range(1, 5).Select(i => new SocialSnippet($"image {i}", SnippetType.Image, $"https://example.com/{i}.png"));

        var posts = Compose([new("Five images"), .. images]);

        Assert.AreSequenceEqual([4, 1], posts.Select(post => post.Images.Count).ToList());
    }
}
