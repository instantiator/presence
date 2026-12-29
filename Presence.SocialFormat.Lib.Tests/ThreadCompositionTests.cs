using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Networks.AT;
using Presence.SocialFormat.Lib.Networks.Slack;
using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Tests.Composition.Helpers;
using Presence.SocialFormat.Lib.Thread.Composition;

namespace Presence.SocialFormat.Lib.Tests;

[TestClass]
[TestCategory("Unit")]
public class ThreadCompositionTests
{
    [TestMethod]
    public void SimpleThreadComposer_GivenSimpleMessage_ComposesSinglePost()
    {
        var message = new List<SocialSnippet>
        {
            new SocialSnippet
            {
                Text = "Hello, world!",
                SnippetType = SnippetType.Text
            }
        };

        var composer = TestThreadComposer.Simple();
        var thread = composer.Compose(new ThreadCompositionRequest { Message = message });
        Assert.IsTrue(thread.Posts.All(p => p.ComposeText().Length <= composer.PostRules.MaxLength));
        Assert.AreEqual(1, thread.Posts.Count());
        Assert.AreEqual("Hello, world!", thread.Posts.Single().ComposeText());
    }

    [TestMethod]
    public void SimpleThreadComposer_GivenLongSimpleMessage_ComposesMultiplePosts()
    {
        var message = new List<SocialSnippet>
        {
            new SocialSnippet
            {
                Text = "This is a very long text snippet that ought to get split across two posts. The split comes around here and this is almost certainly in the next post.",
                SnippetType = SnippetType.Text
            }
        };

        var composer = TestThreadComposer.Simple();
        var thread = composer.Compose(new ThreadCompositionRequest { Message = message });
        Assert.IsTrue(thread.Posts.All(p => p.ComposeText().Length <= composer.PostRules.MaxLength));
        Assert.AreEqual(2, thread.Posts.Count());
        Assert.AreEqual("This is a very long text snippet that ought to get split across two posts. The split comes\n/1", thread.Posts.ElementAt(0).ComposeText());
        Assert.AreEqual("around here and this is almost certainly in the next post.\n/2", thread.Posts.ElementAt(1).ComposeText());
    }

    [TestMethod]
    public void SimpleThreadComposer_GivenMultipleSnippets_ComposesSinglePost()
    {
        var message = new List<SocialSnippet>
        {
            new SocialSnippet
            {
                Text = "Hello, world!",
                SnippetType = SnippetType.Text
            },
            new SocialSnippet
            {
                Text = "This is a multi-snippet message.",
                SnippetType = SnippetType.Text
            },
            new SocialSnippet
            {
                Text = "With 3 snippets.",
                SnippetType = SnippetType.Text
            }
        };

        var composer = TestThreadComposer.Simple();
        var thread = composer.Compose(new ThreadCompositionRequest { Message = message });
        Assert.IsTrue(thread.Posts.All(p => p.ComposeText().Length <= composer.PostRules.MaxLength));
        Assert.AreEqual(1, thread.Posts.Count());
        Assert.AreEqual("Hello, world! This is a multi-snippet message. With 3 snippets.", thread.Posts.Single().ComposeText());
    }

    [TestMethod]
    public void SimpleThreadComposer_GivenMultipleSnippetsAndBreak_ComposesMultiplePosts()
    {
        var message = new List<SocialSnippet>
        {
            new SocialSnippet
            {
                Text = "Hello, world!",
                SnippetType = SnippetType.Text
            },
            new SocialSnippet
            {
                SnippetType = SnippetType.Break
            },
            new SocialSnippet
            {
                Text = "This is a multi-snippet message.",
                SnippetType = SnippetType.Text
            },
            new SocialSnippet
            {
                Text = "With 3 snippets.",
                SnippetType = SnippetType.Text
            }
        };

        var composer = TestThreadComposer.Simple();
        var thread = composer.Compose(new ThreadCompositionRequest { Message = message });
        Assert.IsTrue(thread.Posts.All(p => p.ComposeText().Length <= composer.PostRules.MaxLength));
        Assert.AreEqual(2, thread.Posts.Count());
        Assert.AreEqual("Hello, world!\n/1", thread.Posts.ElementAt(0).ComposeText());
        Assert.AreEqual("This is a multi-snippet message. With 3 snippets.\n/2", thread.Posts.ElementAt(1).ComposeText());
    }

    [TestMethod]
    public void SimpleThreadComposer_GivenMultipleSnippets_ComposesMultiplePosts()
    {
        var message = new List<SocialSnippet>
        {
            new SocialSnippet
            {
                Text = "This is a very long multi-snippet message. It should get split across several posts.",
                SnippetType = SnippetType.Text
            },
            new SocialSnippet
            {
                Text = "Each post is limited to 100 characters, and this includes the post counter.",
                SnippetType = SnippetType.Text
            },
            new SocialSnippet
            {
                Text = "The post counter appears when there is more than 1 post in the thread.",
                SnippetType = SnippetType.Text
            },
            new SocialSnippet
            {
                Text = "This test deals with only text-type posts for now.",
                SnippetType = SnippetType.Text
            }
        };

        var composer = TestThreadComposer.Simple();
        var thread = composer.Compose(new ThreadCompositionRequest { Message = message });
        Assert.AreEqual(3, thread.Posts.Count());
        Assert.IsTrue(thread.Posts.All(p => p.ComposeText().Length <= composer.PostRules.MaxLength));
        Assert.AreEqual("This is a very long multi-snippet message. It should get split across several posts. Each post is\n/1", thread.Posts.ElementAt(0).ComposeText());
        Assert.AreEqual("limited to 100 characters, and this includes the post counter. The post counter appears when\n/2", thread.Posts.ElementAt(1).ComposeText());
        Assert.AreEqual("there is more than 1 post in the thread. This test deals with only text-type posts for now.\n/3", thread.Posts.ElementAt(2).ComposeText());
    }

    [TestMethod]
    public void SimpleThreadComposer_WithoutCounters_GivenMultipleSnippets_ComposesMultiplePostsWithoutCounters()
    {
        var message = new List<SocialSnippet>
        {
            new SocialSnippet
            {
                Text = "This is a very long multi-snippet message. It should get split across several posts.",
                SnippetType = SnippetType.Text
            },
            new SocialSnippet
            {
                Text = "Each post is limited to 100 characters, and this includes the post counter.",
                SnippetType = SnippetType.Text
            },
            new SocialSnippet
            {
                Text = "The post counter appears when there is more than 1 post in the thread.",
                SnippetType = SnippetType.Text
            },
            new SocialSnippet
            {
                Text = "This test deals with only text-type posts for now.",
                SnippetType = SnippetType.Text
            }
        };

        var composer = TestThreadComposer.SimpleWithoutCounters();
        var thread = composer.Compose(new ThreadCompositionRequest { Message = message });
        Assert.AreEqual(3, thread.Posts.Count());
        Assert.IsTrue(thread.Posts.All(p => p.ComposeText().Length <= composer.PostRules.MaxLength));
        Assert.AreEqual("This is a very long multi-snippet message. It should get split across several posts. Each post is", thread.Posts.ElementAt(0).ComposeText());
        Assert.AreEqual("limited to 100 characters, and this includes the post counter. The post counter appears when there", thread.Posts.ElementAt(1).ComposeText());
        Assert.AreEqual("is more than 1 post in the thread. This test deals with only text-type posts for now.", thread.Posts.ElementAt(2).ComposeText());
    }

    [TestMethod]
    public void SimpleThreadComposer_GivenMultipleSnippetsAndTags_ComposesSinglePost()
    {
        var message = new List<SocialSnippet>
        {
            new SocialSnippet
            {
                Text = "Hello, world!",
                SnippetType = SnippetType.Text
            },
            new SocialSnippet
            {
                Text = "This is a multi-snippet message.",
                SnippetType = SnippetType.Text
            },
            new SocialSnippet
            {
                Text = "With 3 snippets.",
                SnippetType = SnippetType.Text
            }
        };

        var tags = new List<SocialSnippet> {
            new SocialSnippet
            {
                Text = "#TagOne",
                SnippetType = SnippetType.Tag
            },
            new SocialSnippet
            {
                Text = "#TagTwo",
                SnippetType = SnippetType.Tag
            }
        };

        var composer = TestThreadComposer.Simple();
        var thread = composer.Compose(new ThreadCompositionRequest { Message = message, Tags = tags });
        Assert.IsTrue(thread.Posts.All(p => p.ComposeText().Length <= composer.PostRules.MaxLength));
        Assert.AreEqual(1, thread.Posts.Count());
        Assert.AreEqual(2, thread.Posts.Single().Suffix.Count());
        Assert.AreEqual("Hello, world! This is a multi-snippet message. With 3 snippets.\n#TagOne #TagTwo", thread.Posts.Single().ComposeText());
    }

    [TestMethod]
    public void SimpleThreadComposer_GivenMultipleSnippetsAndTags_ComposesMultiplePosts()
    {
        var message = new List<SocialSnippet>
        {
            new SocialSnippet
            {
                Text = "Hello, world!",
                SnippetType = SnippetType.Text
            },
            new SocialSnippet
            {
                Text = "This is a multi-snippet message.",
                SnippetType = SnippetType.Text
            },
            new SocialSnippet
            {
                Text = "With 6 snippets.",
                SnippetType = SnippetType.Text
            },
            new SocialSnippet
            {
                Text = "This is snippet 4.",
                SnippetType = SnippetType.Text
            },
            new SocialSnippet
            {
                Text = "This is snippet 5.",
                SnippetType = SnippetType.Text
            },
            new SocialSnippet
            {
                Text = "This is snippet 6 (the last snippet).",
                SnippetType = SnippetType.Text
            }
        };

        var tags = new List<SocialSnippet> {
            new SocialSnippet
            {
                Text = "#TagOne",
                SnippetType = SnippetType.Tag
            },
            new SocialSnippet
            {
                Text = "#TagTwo",
                SnippetType = SnippetType.Tag
            }
        };

        var composer = TestThreadComposer.Simple();
        var thread = composer.Compose(new ThreadCompositionRequest { Message = message, Tags = tags });
        Assert.IsTrue(thread.Posts.All(p => p.ComposeText().Length <= composer.PostRules.MaxLength));
        Assert.AreEqual(2, thread.Posts.Count());
        Assert.IsTrue(thread.Posts.All(p => p.Suffix.Count(s => s.SnippetType == SnippetType.Tag) == 2));
        Assert.IsTrue(thread.Posts.All(p => p.Suffix.Count(s => s.SnippetType == SnippetType.Counter) == 1));
        Assert.AreEqual("Hello, world! This is a multi-snippet message. With 6 snippets. This is snippet\n/1 #TagOne #TagTwo", thread.Posts.ElementAt(0).ComposeText());
        Assert.AreEqual("4. This is snippet 5. This is snippet 6 (the last snippet).\n/2 #TagOne #TagTwo", thread.Posts.ElementAt(1).ComposeText());
    }

    [TestMethod]
    public void SimpleThreadComposer_WithCounterPrefix_GivenMultipleSnippets_ComposesMultiplePosts()
    {
        var message = new List<SocialSnippet>
        {
            new SocialSnippet
            {
                Text = "This is a very long multi-snippet message. It should get split across several posts.",
                SnippetType = SnippetType.Text
            },
            new SocialSnippet
            {
                Text = "Each post is limited to 100 characters, and this includes the post counter.",
                SnippetType = SnippetType.Text
            },
            new SocialSnippet
            {
                Text = "The post counter appears when there is more than 1 post in the thread.",
                SnippetType = SnippetType.Text
            },
            new SocialSnippet
            {
                Text = "This test deals with only text-type posts for now.",
                SnippetType = SnippetType.Text
            }
        };

        var composer = TestThreadComposer.SimpleWithCounterPrefix();
        var thread = composer.Compose(new ThreadCompositionRequest { Message = message });
        Assert.AreEqual(3, thread.Posts.Count());
        Assert.IsTrue(thread.Posts.All(p => p.ComposeText().Length <= composer.PostRules.MaxLength));
        Assert.AreEqual("1. This is a very long multi-snippet message. It should get split across several posts. Each post is", thread.Posts.ElementAt(0).ComposeText());
        Assert.AreEqual("2. limited to 100 characters, and this includes the post counter. The post counter appears when", thread.Posts.ElementAt(1).ComposeText());
        Assert.AreEqual("3. there is more than 1 post in the thread. This test deals with only text-type posts for now.", thread.Posts.ElementAt(2).ComposeText());
    }

    [TestMethod]
    [DataRow(SocialNetwork.AT)]
    [DataRow(SocialNetwork.SlackWebhook)]
    public void Compose_GivenTextThatFillsAPost_ComposesOnePostWithoutANumber(SocialNetwork network)
    {
        var composer = ComposerFactory.ForNetwork(network);
        var text = TextOfLength(composer.PostRules.MaxLength);

        Assert.AreSequenceEqual([text], Compose(composer, new SocialSnippet(text)));
    }

    [TestMethod]
    [DataRow(SocialNetwork.AT, "1. {word}", "2. word")]
    [DataRow(SocialNetwork.SlackWebhook, "{word} /1", "word /2")]
    public void Compose_GivenOneCharacterMoreThanAPost_ComposesTwoNumberedPosts(SocialNetwork network, string first, string second)
    {
        var composer = ComposerFactory.ForNetwork(network);
        var text = TextOfLength(composer.PostRules.MaxLength + 1);

        var posts = Compose(composer, new SocialSnippet(text));

        Assert.AreSequenceEqual([first.Replace("{word}", text.Split(' ')[0]), second], posts);
    }

    [TestMethod]
    [DataRow(295, 1)]
    [DataRow(296, 2)]
    public void Compose_GivenTextAndTagsThatFillAPost_ComposesOnePost(int length, int expectedPosts)
    {
        var posts = Compose(new ATThreadComposer(), [new SocialSnippet(TextOfLength(length))], [new SocialSnippet("tag", SnippetType.Tag)]);

        Assert.HasCount(expectedPosts, posts);
    }

    [TestMethod]
    [DataRow(297, 1)]
    [DataRow(298, 2)]
    public void Compose_WhenASinglePostIsNumbered_LeavesRoomForItsNumber(int length, int expectedPosts)
    {
        var composer = new ATThreadComposer(ATThreadComposer.AtThreadCompositionRules with { OnlyCountThreads = false });

        var posts = Compose(composer, new SocialSnippet(TextOfLength(length)));

        Assert.HasCount(expectedPosts, posts);
        Assert.StartsWith("1. ", posts[0]);
    }

    /// <summary>
    /// Making room for a number shortens this link by a whole word, which leaves enough space for the text after it.
    /// </summary>
    [TestMethod]
    public void Compose_GivenAShortenedLinkThatLeavesRoom_ComposesOnePostWithoutANumber()
    {
        var composer = new SimpleThreadComposer(postRules: SimpleThreadComposer.SimplePostRenderRules with { MaxLength = 30 });
        var link = new SocialSnippet("aaaaaaaaaaaaaaaaaaaa bbbbbbbb cccc", SnippetType.Link, "https://example.com");

        Assert.AreSequenceEqual(["aaaaaaaaaaaaaaaaaaaa… end"], Compose(composer, link, new SocialSnippet("end")));
    }

    /// <summary>A long word, followed by a short one.</summary>
    private static string TextOfLength(int length) => new string('a', length - 5) + " word";

    private static List<string> Compose(IThreadComposer composer, params SocialSnippet[] message) => Compose(composer, message, []);

    /// <returns>The text of each post, after checking that none is over the limit.</returns>
    private static List<string> Compose(IThreadComposer composer, SocialSnippet[] message, SocialSnippet[] tags)
    {
        var thread = composer.Compose(new ThreadCompositionRequest { Message = message, Tags = tags });
        Assert.IsTrue(thread.Success, thread.ExceptionMessage);

        var posts = thread.Posts.Select(p => p.ComposeText()).ToList();
        Assert.IsTrue(posts.All(p => p.Length <= composer.PostRules.MaxLength));
        return posts;
    }
}
