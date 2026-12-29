using Presence.SocialFormat.Lib.Constants;
using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.IO;
using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Thread.Builder;

namespace Presence.SocialFormat.Lib.Tests;

[TestClass]
[TestCategory("Unit")]
public class OutputTests
{
    /// <summary>Two posts for Bluesky, with one of everything a post can hold, and a thread for the Console that fails.</summary>
    private static ThreadCompositionResponse Sample()
    {
        SocialSnippet[] message =
        [
            new("Read the"),
            new("guide", SnippetType.Link, "https://example.com/guide"),
            new(".") { NoSpaceBefore = true },
            new("An icon", SnippetType.Image, "https://example.com/icon.png"),
            new() { SnippetType = SnippetType.Break },
            new("Goodbye")
        ];
        var response = new ThreadBuilder(SocialNetwork.AT).WithMessages(message).WithTag(new("Presence", SnippetType.Tag)).Build();

        var failed = new ComposedThread(new() { Network = SocialNetwork.Console }, [], false, new InvalidOperationException("Too long"));
        response.Threads.Add(SocialNetwork.Console, failed);
        return response;
    }

    [TestMethod]
    public void JsonThread_LeavesOutTheLengthRule()
    {
        var sample = Sample();
        var post = new CommonPost(0, sample.Threads[SocialNetwork.AT].Posts.First().Rules with { CountLength = (_, text) => 2 * text.Length })
        {
            Message = [new("Hello")]
        };
        sample.Threads[SocialNetwork.AT] = new(new() { Network = SocialNetwork.AT }, [post], true, null);
        Assert.AreEqual(10, post.Length);

        var written = ThreadCompositionResponseOutputWriter.Encode(OutputFormat.JSON, sample);

        Assert.DoesNotContain("CountLength", written, StringComparison.OrdinalIgnoreCase);
        Assert.AreEqual(5, Read(written).Threads[SocialNetwork.AT].Posts.Single().Length);
    }

    [TestMethod]
    public void JsonThread_ReadsBackTheSame()
    {
        var written = ThreadCompositionResponseOutputWriter.Encode(OutputFormat.JSON, Sample());
        var read = Read(written);

        Assert.AreEqual(written, ThreadCompositionResponseOutputWriter.Encode(OutputFormat.JSON, read));

        var posts = read.Threads[SocialNetwork.AT].Posts.ToList();
        Assert.AreSequenceEqual(["1. Read the guide. #Presence", "2. Goodbye"], posts.Select(p => p.ComposeText()));
        Assert.AreEqual("https://example.com/guide", posts[0].Message.ElementAt(1).Reference);
        Assert.AreEqual("https://example.com/icon.png", posts[0].Images.Single().SourceUrl);
        Assert.AreEqual("An icon", posts[0].Images.Single().AltText);

        var failed = read.Threads[SocialNetwork.Console];
        Assert.IsFalse(read.FullSuccess);
        Assert.IsFalse(failed.Success);
        Assert.AreEqual("InvalidOperationException", failed.ExceptionType);
        Assert.AreEqual("Too long", failed.ExceptionMessage);
    }

    [TestMethod]
    public void HumanReadableThread_ShowsPostsAndErrors()
    {
        Assert.AreEqual(
            """
            Network: AT ✅
            ---
             ⏩ 1. Read the guide. #Presence
               ---
             ⏩ 2. Goodbye

            Network: Console ❌
            ---

               ---
             ❌ InvalidOperationException: Too long

            """,
            ThreadCompositionResponseOutputWriter.Encode(OutputFormat.HR, Sample()));
    }

    [TestMethod]
    public void MarkdownThread_ShowsPostsImagesAndErrors()
    {
        Assert.AreEqual(
            """
            ## AT

            1. Read the guide. #Presence

            | Image 1 |
            |-|
            |![An icon](https://example.com/icon.png) |

            2. Goodbye

            ## Console

            ❌ InvalidOperationException: Too long

            """,
            ThreadCompositionResponseOutputWriter.Encode(OutputFormat.MD, Sample()));
    }

    private static ThreadCompositionResponse Read(string json)
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, json);
            return ThreadCompositionResponseInputReader.Decode(path);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
