using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.Networks.Discord;
using Presence.SocialFormat.Lib.Post;

namespace Presence.SocialFormat.Lib.Tests;

[TestClass]
[TestCategory("Unit")]
public class DiscordThreadComposerTests
{
    /// <summary>Composes a thread, and checks that every post is within the limit as it's sent.</summary>
    private static List<CommonPost> Compose(ThreadCompositionRequest request)
    {
        var thread = new DiscordThreadComposer().Compose(request);
        Assert.IsTrue(thread.Success, thread.ExceptionMessage);
        Assert.IsTrue(thread.Posts.All(post => DiscordMarkdown.Compose(post).Length <= 2000));
        return thread.Posts.ToList();
    }

    private static List<CommonPost> Compose(params SocialSnippet[] message) => Compose(new ThreadCompositionRequest { Message = message });

    [TestMethod]
    [DataRow(2000, 1)]
    [DataRow(2001, 2)]
    public void Text_OfUpTo2000Characters_IsOnePost(int length, int expectedPosts)
        => Assert.HasCount(expectedPosts, Compose(new SocialSnippet(new string('a', length))));

    [TestMethod]
    public void LongText_IsNumberedAfterEachPost()
    {
        var posts = Compose(new SocialSnippet(string.Join(' ', Enumerable.Repeat("0123456789", 500))));

        Assert.HasCount(3, posts);
        for (var i = 0; i < posts.Count; i++) { Assert.EndsWith($" /{i + 1}", posts[i].ComposeText()); }
    }

    [TestMethod]
    public void LinkAddresses_CountTowardsTheLimit()
    {
        var link = new SocialSnippet("[link]", SnippetType.Link, "https://example.com/a/long/address?with=several&extra=parameters");

        var posts = Compose(Enumerable.Repeat(link, 100).ToArray());

        Assert.IsGreaterThan(3, posts.Count);
        Assert.AreEqual(100, posts.Sum(post => post.Message.Count()));
    }

    [TestMethod]
    public void ElevenImages_ContinueInTheNextPost()
    {
        var images = Enumerable.Range(1, 11).Select(i => new SocialSnippet($"image {i}", SnippetType.Image, $"https://example.com/{i}.png"));

        var posts = Compose([new("Eleven images"), .. images]);

        Assert.AreSequenceEqual([10, 1], posts.Select(post => post.Images.Count).ToList());
    }

    [TestMethod]
    public void Tags_AreOnTheFirstPostOnly()
    {
        var posts = Compose(new ThreadCompositionRequest
        {
            Message = [new("first"), new() { SnippetType = SnippetType.Break }, new("second")],
            Tags = [new("Presence", SnippetType.Tag)]
        });

        Assert.AreSequenceEqual([1, 0], posts.Select(post => post.Suffix.Count(s => s.SnippetType == SnippetType.Tag)).ToList());
    }
}
