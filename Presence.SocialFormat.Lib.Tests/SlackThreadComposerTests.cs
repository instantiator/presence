using Presence.SocialFormat.Lib.Networks.Slack;
using Presence.SocialFormat.Lib.Post;

namespace Presence.SocialFormat.Lib.Tests;

[TestClass]
[TestCategory("Unit")]
public class SlackThreadComposerTests
{
    [TestMethod]
    public void SlackThreadComposer_PostsHave_4000CharLimit_and_Counters()
    {
        var composer = new SlackThreadComposer();

        for (int i = 1; i < 8; i++)
        {
            // form a long snippet
            var snippet = new SocialSnippet()
            {
                Text = string.Join(' ', Enumerable.Repeat("0123456789", i * 100)),
                SnippetType = SnippetType.Text
            };

            var thread = composer.Compose(new Lib.DTO.ThreadCompositionRequest()
            {
                Message = [snippet],
                Tags = []
            });

            Assert.IsTrue(thread.Posts.Any());
            Assert.IsTrue(thread.Posts.All(p => p.ComposeText().Length <= 4000));
            if (thread.Posts.Count() > 1)
            {
                Assert.IsTrue(thread.Posts.All(p => p.Prefix.Concat(p.Suffix).Count() == 1));
                Assert.IsTrue(thread.Posts.All(p => p.Prefix.Concat(p.Suffix).Single().SnippetType == SnippetType.Counter));
            }
            else
            {
                Assert.IsTrue(thread.Posts.All(p => !p.Prefix.Concat(p.Suffix).Any()));
            }
        }
    }

    /// <summary>Composes with Slack's usual rules, and checks that every post counts what's sent, and is within the limit.</summary>
    private static List<CommonPost> Compose(params SocialSnippet[] message)
    {
        var thread = new SlackThreadComposer().Compose(new Lib.DTO.ThreadCompositionRequest { Message = message });
        Assert.IsTrue(thread.Success, thread.ExceptionMessage);
        foreach (var post in thread.Posts)
        {
            Assert.AreEqual(SlackMrkdwn.Compose(post).Length, post.Length);
            Assert.IsLessThanOrEqualTo(4000, post.Length);
        }
        return thread.Posts.ToList();
    }

    [TestMethod]
    public void NearlyFullPost_WithLinksAndAmpersands_StaysWithinTheLimit_AsSent()
    {
        SocialSnippet[] part = [new("this & that"), new("the guide", SnippetType.Link, "https://example.com/guide?a=1&b=2"), new(".") { NoSpaceBefore = true }];

        // about 3,900 characters as shown, and more than twice that as sent
        var posts = Compose(Enumerable.Repeat(part, 170).SelectMany(p => p).ToArray());

        Assert.IsGreaterThan(2, posts.Count);
        Assert.AreEqual(170, posts.Sum(p => p.Message.Count(s => s.SnippetType == SnippetType.Link)));
    }

    [TestMethod]
    public void LinkThatFitsOnlyWithoutItsAddress_GoesInTheNextPost()
    {
        var posts = Compose(new(new string('a', 3980)), new("link", SnippetType.Link, "https://instantiator.dev/presence/"));

        Assert.HasCount(2, posts);
        Assert.AreEqual("<https://instantiator.dev/presence/|link> /2", SlackMrkdwn.Compose(posts[1]));
    }

    [TestMethod]
    public void TextOfOnlyAmpersands_IsSplitWithoutLosingAny()
    {
        var posts = Compose(new SocialSnippet(new string('&', 900)));

        Assert.HasCount(2, posts);
        Assert.AreEqual(900, posts.Sum(p => p.ComposeText().Count(c => c == '&')));
    }

    [TestMethod]
    [DataRow(4000, 1)]
    [DataRow(4001, 2)]
    public void PostThatExactlyFitsAsSent_IsNotSplit(int lengthAsSent, int expectedPosts)
    {
        const string sentLink = " <https://example.com|link>";

        var posts = Compose(new(new string('a', lengthAsSent - sentLink.Length)), new("link", SnippetType.Link, "https://example.com"));

        Assert.HasCount(expectedPosts, posts);
    }
}
