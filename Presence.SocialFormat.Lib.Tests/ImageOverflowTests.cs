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

    private static SocialSnippet[] Pictures(int images, bool finalBreak) =>
    [
        new("Pictures"),
        .. Enumerable.Range(1, images).Select(i => new SocialSnippet($"Image {i}", SnippetType.Image, $"https://example.com/{i}.png")),
        .. finalBreak ? [new SocialSnippet { SnippetType = SnippetType.Break }] : Array.Empty<SocialSnippet>(),
    ];

    private static List<CommonPost> Compose(IThreadComposer composer, SocialSnippet[] message)
    {
        var thread = composer.Compose(new ThreadCompositionRequest { Message = message, Tags = Tags });
        Assert.IsTrue(thread.Success, thread.ExceptionMessage);
        return thread.Posts.ToList();
    }
}
