using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.Networks.AT;
using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Tests.Composition.Helpers;
using Presence.SocialFormat.Lib.Thread.Composition;

namespace Presence.SocialFormat.Lib.Tests;

/// <summary>More images than a post can hold.</summary>
[TestClass]
[TestCategory("Unit")]
public class ImageOverflowTests
{
    private static readonly SocialSnippet[] Tags = [new("tag", SnippetType.Tag)];

    [TestMethod]
    [DataRow(false)]
    [DataRow(true)]
    public void Compose_GivenFourImages_ComposesOnePost(bool finalBreak)
    {
        var posts = Compose(new ATThreadComposer(), Pictures(4, finalBreak));

        Assert.AreSequenceEqual(["Pictures #tag"], posts.Select(p => p.ComposeText().Trim()).ToList());
        Assert.HasCount(4, posts.Single().Images);
    }

    [TestMethod]
    [DataRow(5, false, new[] { 4, 1 })]
    [DataRow(5, true, new[] { 4, 1 })]
    [DataRow(9, false, new[] { 4, 4, 1 })]
    [DataRow(9, true, new[] { 4, 4, 1 })]
    public void Compose_GivenTooManyImages_NumbersTheExtraPosts(int images, bool finalBreak, int[] expectedImages)
    {
        var posts = Compose(new ATThreadComposer(), Pictures(images, finalBreak));

        string[] expected = ["1. Pictures #tag", "2. (continued...)", "3. (continued...)"];
        Assert.AreSequenceEqual(expected.Take(expectedImages.Length).ToList(), posts.Select(p => p.ComposeText().Trim()).ToList());
        Assert.AreSequenceEqual(expectedImages, posts.Select(p => p.Images.Count).ToList());
        Assert.AreSequenceEqual(
            Enumerable.Range(1, images).Select(i => $"Image {i}").ToList(),
            posts.SelectMany(p => p.Images).Select(i => i.AltText).ToList());
    }

    [TestMethod]
    public void Compose_GivenTagsOnAllPosts_TagsTheExtraPostToo()
    {
        var posts = Compose(TestThreadComposer.Simple(), Pictures(5, false));

        Assert.AreEqual("(continued...)\n/2 #tag", posts[1].ComposeText());
    }

    [TestMethod]
    public void Compose_GivenAPostAfterTooManyImages_MovesTheExtrasIntoIt()
    {
        SocialSnippet[] message = [.. Pictures(5, true), new("Next")];

        var posts = Compose(new ATThreadComposer(), message);

        Assert.AreSequenceEqual(["1. Pictures #tag", "2. Next"], posts.Select(p => p.ComposeText().Trim()).ToList());
        Assert.AreSequenceEqual([4, 1], posts.Select(p => p.Images.Count).ToList());
    }

    [TestMethod]
    public void Compose_WhenInsertingPostsForImages_NumbersEveryPostInOrder()
    {
        var composer = new SimpleThreadComposer(threadRules: SimpleThreadComposer.SimpleThreadCompositionRules with { ImageOverflowRule = ImageOverflowRule.OverflowInsertNewPost });
        var word = new string('x', 1000);

        var posts = Compose(composer, [.. Pictures(5, true), new(word)]);

        Assert.IsGreaterThan(10, posts.Count);
        Assert.Contains("(continued...)", posts[1].ComposeText());
        Assert.HasCount(1, posts[1].Images);
        Assert.AreSequenceEqual(Enumerable.Range(1, posts.Count).Select(i => $"{i}.").ToList(), posts.Select(Counter).ToList());
        Assert.AreSequenceEqual(Enumerable.Range(0, posts.Count).ToList(), posts.Select(p => p.Index).ToList());
        Assert.IsTrue(posts.All(p => p.ComposeText().Length <= 100));
        Assert.AreEqual(word, string.Concat(posts.Skip(2).SelectMany(p => p.Message).Select(s => s.Text)));
    }

    /// <summary>
    /// Without the post for surplus images, the long word would be in post 9, and fill it exactly.
    /// </summary>
    [TestMethod]
    public void Compose_GivenInsertRule_KeepsAFullPostWithinTheLimitWhenItsNumberGrows()
    {
        SocialSnippet[] message = [.. Pictures(5, true), .. Enumerable.Range(0, 7).SelectMany(_ => Pictures(0, true)), new(new string('x', 297))];

        var posts = Compose(AtComposer(ImageOverflowRule.OverflowInsertNewPost), message);

        Assert.HasCount(11, posts);
        Assert.AreEqual(300, posts[9].ComposeText().Length);
        Assert.AreEqual("11. x", posts[10].ComposeText().Trim());
    }

    [TestMethod]
    [DataRow(ImageOverflowRule.OverflowIntoNextPost, new[] { 4, 4, 2 })]
    [DataRow(ImageOverflowRule.OverflowInsertNewPost, new[] { 4, 1, 4, 1 })]
    public void Compose_WhenImagesMove_KeepsImagesInOrder(ImageOverflowRule rule, int[] expectedImages)
    {
        SocialSnippet[] message = [.. Pictures(5, true), new("Next"), .. Images(6, 5)];

        var posts = Compose(AtComposer(rule), message);

        Assert.AreSequenceEqual(expectedImages, posts.Select(p => p.Images.Count).ToList());
        Assert.AreSequenceEqual(
            Enumerable.Range(1, 10).Select(i => $"Image {i}").ToList(),
            posts.SelectMany(p => p.Images).Select(i => i.AltText).ToList());
    }

    private static ATThreadComposer AtComposer(ImageOverflowRule rule) =>
        new(ATThreadComposer.AtThreadCompositionRules with { ImageOverflowRule = rule });

    private static string Counter(CommonPost post) =>
        post.Prefix.Concat(post.Suffix).Single(s => s.SnippetType == SnippetType.Counter).Text!.Trim();

    private static SocialSnippet[] Pictures(int images, bool finalBreak) =>
    [
        new("Pictures"),
        .. Images(1, images),
        .. finalBreak ? [new SocialSnippet { SnippetType = SnippetType.Break }] : Array.Empty<SocialSnippet>(),
    ];

    private static IEnumerable<SocialSnippet> Images(int first, int count) =>
        Enumerable.Range(first, count).Select(i => new SocialSnippet($"Image {i}", SnippetType.Image, $"https://example.com/{i}.png"));

    private static List<CommonPost> Compose(IThreadComposer composer, SocialSnippet[] message)
    {
        var thread = composer.Compose(new ThreadCompositionRequest { Message = message, Tags = Tags });
        Assert.IsTrue(thread.Success, thread.ExceptionMessage);
        return thread.Posts.ToList();
    }
}
