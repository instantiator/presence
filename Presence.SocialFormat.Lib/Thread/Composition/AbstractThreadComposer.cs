using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.Helpers;
using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Post;

namespace Presence.SocialFormat.Lib.Thread.Composition;

public abstract class AbstractThreadComposer : IThreadComposer
{
    private static Dictionary<SocialNetwork, int> _counters = new Dictionary<SocialNetwork, int>();

    public ThreadComposerIdentity Identity { get; protected set; }
    public PostRenderRules PostRules { get; protected set; }
    public ThreadCompositionRules ThreadRules { get; protected set; }

    protected AbstractThreadComposer(SocialNetwork network, ThreadCompositionRules threadRules, PostRenderRules postRules)
    {
        ThreadRules = threadRules;
        PostRules = postRules;
        Identity = new ThreadComposerIdentity() { Network = network, Index = GetCounter(network) };
    }

    public static int GetCounter(SocialNetwork network)
    {
        if (!_counters.ContainsKey(network))
        {
            _counters[network] = 0;
        }
        return _counters[network]++;
    }

    public abstract SocialSnippet CreatePostCounter(int index);
    public ComposedThread Compose(ThreadCompositionRequest request)
    {
        var success = false;
        var posts = new List<CommonPost>();
        Exception? exception = null;
        try
        {
            // read once, as every post measures its tags repeatedly
            var tags = request.Tags.ToList();
            foreach (var snippet in request.Message)
            {
                if (snippet.SnippetType != SnippetType.Break)
                {
                    AddSnippet(posts, snippet, tags);
                }
                else if (posts.LastOrDefault() is { } finished)
                {
                    finished.MarkedComplete = true;
                }
            }
            UpliftPostImages(posts);
            ArrangePostImages(posts);

            // if only 1 post, remove the counter from all posts
            if (posts.Count < 2 && ThreadRules.OnlyCountThreads)
            {
                posts = posts.Select(post =>
                {
                    post.Prefix = post.Prefix.Where(s => s.SnippetType != SnippetType.Counter);
                    post.Suffix = post.Suffix.Where(s => s.SnippetType != SnippetType.Counter);
                    return post;
                }).ToList();
            }
            success = true;
        }
        catch (Exception e)
        {
            exception = e;
            success = false;
        }
        return new ComposedThread(Identity, posts, success, exception);
    }

    protected static void UpliftPostImages(IEnumerable<CommonPost> posts)
    {
        foreach (var (post, index) in posts.Select((p, i) => (p, i)))
        {
            var snippet_images = post.Message.Where(snippet => snippet.SnippetType == SnippetType.Image);
            var snippets_with_images = post.Message.Where(snippet => snippet.Images.Count > 0).ToList();

            // append images to post
            post.Images.AddRange(snippet_images.Select(snippet => CommonPostImage.From(snippet)));
            post.Images.AddRange(snippets_with_images.SelectMany(snippet => snippet.Images.Select(image => CommonPostImage.From(image))));

            // remove snippet images from the post, leaving the request's snippets as they were
            post.Message = post.Message
                .Where(s => s.SnippetType != SnippetType.Image)
                .Select(s => s.Images.Count > 0 ? s.WithoutImages() : s)
                .ToList();
        }
    }

    protected void ArrangePostImages(List<CommonPost> posts)
    {
        int index = 0;
        while (index < posts.Count)
        {
            var post = posts[index];
            if (post.Images.Count > ThreadRules.MaxImagesPerPost)
            {
                switch (ThreadRules.ImageOverflowRule)
                {
                    case ImageOverflowRule.DropImages:
                        post.Images = post.Images.Take(ThreadRules.MaxImagesPerPost).ToList();
                        break;
                    case ImageOverflowRule.OverflowIntoNextPost:
                        var overflowIntoNext = post.Images.Skip(ThreadRules.MaxImagesPerPost).ToList();
                        post.Images = post.Images.Take(ThreadRules.MaxImagesPerPost).ToList();
                        if (index + 1 < posts.Count)
                            posts[index + 1].Images.AddRange(overflowIntoNext);
                        else
                            posts.Insert(index + 1, CommonPost.ImageOverflowPost(index + 1, PostRules, overflowIntoNext, ThreadRules.ImageOverflowText, post.Prefix, post.Suffix));
                        break;
                    case ImageOverflowRule.OverflowInsertNewPost:
                        var overflowInsert = post.Images.Skip(ThreadRules.MaxImagesPerPost).ToList();
                        post.Images = post.Images.Take(ThreadRules.MaxImagesPerPost).ToList();
                        posts.Insert(index + 1, CommonPost.ImageOverflowPost(index + 1, PostRules, overflowInsert, ThreadRules.ImageOverflowText, post.Prefix, post.Suffix));
                        break;
                }
            }
            index++;
        }

        // renumber
        posts.Select((p, i) => (p, i)).ToList().ForEach((pi) => pi.p.Index = pi.i);
    }

    /// <summary>
    /// Adds a snippet to the end of the thread, continuing into new posts as needed.
    ///
    /// NB. A new post joins <paramref name="posts"/> only once it has content, so the thread never holds a blank one.
    /// </summary>
    protected void AddSnippet(List<CommonPost> posts, SocialSnippet snippet, IEnumerable<SocialSnippet> tags)
    {
        var remaining = posts.LastOrDefault() is { MarkedComplete: false } current
            ? AddToStartedPost(current, snippet)
            : snippet;

        // each pass takes some of the snippet into a new post, or raises an error
        while (remaining != null)
        {
            var post = CreateNewPost(posts.Count, tags);
            remaining = AddToEmptyPost(post, remaining);
            posts.Add(post);
        }
    }

    /// <summary>
    /// Adds as much of a snippet as fits after the content of a post, without breaking up words.
    /// </summary>
    /// <returns>What's left for later posts, or null if nothing is.</returns>
    private SocialSnippet? AddToStartedPost(CommonPost post, SocialSnippet snippet)
    {
        if (post.Fits(snippet))
        {
            post.Message = post.Message.Append(snippet);
            return null;
        }
        if (!snippet.MayDivide) { return snippet; }

        var (first, rest) = snippet.Divide(post.MessageSpace, PostRules);
        if (first == null) { return snippet; }

        post.Message = post.Message.Append(first);
        return rest;
    }

    /// <summary>
    /// Adds as much of a snippet as fits into a post that has no content yet, cutting it if it must.
    /// </summary>
    /// <returns>What's left for later posts, or null if nothing is.</returns>
    private SocialSnippet? AddToEmptyPost(CommonPost post, SocialSnippet snippet)
    {
        var (first, rest) = post.Fits(snippet) ? (snippet, null) : CutForEmptyPost(snippet, post.MessageSpace);
        post.Message = post.Message.Append(first);
        return rest;
    }

    /// <summary>
    /// Cuts a snippet that is too long for a whole post.
    ///
    /// In order of preference:
    /// 1. A link has the text it shows shortened.
    /// 2. Text is divided between words.
    /// 3. A web address that is too long by itself becomes a link, and is shortened.
    /// 4. Any other word that is too long by itself is split.
    /// </summary>
    /// <param name="snippet">The text or link to cut.</param>
    /// <param name="space">The length available in the post.</param>
    /// <returns>The part for the post, and what's left for later posts.</returns>
    private (SocialSnippet First, SocialSnippet? Leftover) CutForEmptyPost(SocialSnippet snippet, int space)
    {
        if (snippet.SnippetType == SnippetType.Link) { return (ShortenLink(snippet, space), null); }
        if (!snippet.MayDivide) { throw SocialSnippet.TooLarge(); }

        var (first, rest) = snippet.Divide(space, PostRules);
        if (first != null && !string.IsNullOrWhiteSpace(first.Text)) { return (first, rest); }

        var word = snippet.Text?.Split(PostRules.SplitSnippetTextOn)[0] ?? string.Empty;
        if (word.Length <= space || word.ToUri()?.UriIsHttp() != true) { return snippet.SplitWord(space, PostRules); }

        var (address, afterAddress) = snippet.SplitWord(word.Length, PostRules);
        var link = new SocialSnippet(word, SnippetType.Link, word, address.Images);
        return (ShortenLink(link, space), afterAddress);
    }

    /// <summary>
    /// Shortens the text a link shows, keeping where it leads.
    ///
    /// NB. Not possible if the network shows the address itself.
    /// </summary>
    private SocialSnippet ShortenLink(SocialSnippet link, int space) =>
        PostRules.ShowLinkUrls ? throw SocialSnippet.TooLarge() : link.Truncate(space, PostRules);

    protected CommonPost CreateNewPost(int index, IEnumerable<SocialSnippet> tags)
    {
        var prefixSnippets = new IEnumerable<SocialSnippet>[] {
            ThreadRules.PostCounterPrefix ? new[] { CreatePostCounter(index) } : []
        }.SelectMany(ss => ss);

        var suffixSnippets = new IEnumerable<SocialSnippet>[]
        {
            ThreadRules.PostCounterSuffix ? new[] { CreatePostCounter(index) } : [],
            ThreadRules.TagsOnAllPosts || (ThreadRules.TagsOnFirstPost && index == 0) ? tags : [],
        }.SelectMany(ss => ss);

        var post = new CommonPost(index, PostRules) { Prefix = prefixSnippets, Suffix = suffixSnippets };

        if (post.MessageSpace <= PostRules.WordSpace.Length + PostRules.MinAcceptableSpace)
        {
            throw new InvalidOperationException($"Insufficient space in new post: {post.MessageSpace} (min = {PostRules.MinAcceptableSpace})");
        }

        return post;
    }
    protected bool Fits(CommonPost currentPost, SocialSnippet nextSnippet)
    {
        return currentPost.MessageSpace >= nextSnippet.Compose(PostRules).Length;
    }
}
