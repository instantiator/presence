using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.Helpers;
using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Post;

namespace Presence.SocialFormat.Lib.Thread.Composition;

/// <summary>
/// Divides a message into posts, and adds the numbers, tags and images.
///
/// To support a network, extend <see cref="SimpleThreadComposer"/> instead, which adds numbers in the usual style.
/// </summary>
public abstract class AbstractThreadComposer : IThreadComposer
{
    /// <inheritdoc/>
    public ThreadComposerIdentity Identity { get; }

    /// <inheritdoc/>
    public PostRenderRules PostRules { get; }

    /// <inheritdoc/>
    public ThreadCompositionRules ThreadRules { get; }

    /// <summary>Creates a composer for a network, with the rules it keeps to.</summary>
    protected AbstractThreadComposer(SocialNetwork network, ThreadCompositionRules threadRules, PostRenderRules postRules)
    {
        ThreadRules = threadRules;
        PostRules = postRules;
        Identity = new ThreadComposerIdentity() { Network = network };
    }

    /// <summary>Creates the snippet that numbers a post.</summary>
    /// <param name="index">The post's position in the thread, from 0.</param>
    protected abstract SocialSnippet CreatePostCounter(int index);

    /// <inheritdoc/>
    public ComposedThread Compose(ThreadCompositionRequest request)
    {
        var posts = new List<CommonPost>();
        try
        {
            // read once, as every post measures its tags repeatedly
            var tags = request.Tags.ToList();
            var message = request.Message.ToList();

            // numbers take up space, so first find out if the message fits one post without them
            ComposePosts(posts, message, tags, numbered: !ThreadRules.OnlyCountThreads);
            if (posts.Count > 1 && ThreadRules.OnlyCountThreads)
            {
                posts.Clear();
                ComposePosts(posts, message, tags, numbered: true);
            }
            // rarely, a link shortened to make room for a number leaves enough space for one post after all
            if (posts.Count == 1 && ThreadRules.OnlyCountThreads) { RemoveNumber(posts[0]); }
            if (posts.Count > 0) { posts[0].Title = string.IsNullOrWhiteSpace(request.Title) ? posts[0].DefaultTitle() : request.Title.Trim(); }

            return new ComposedThread(Identity, posts, success: true, e: null);
        }
        catch (Exception e)
        {
            return new ComposedThread(Identity, posts, success: false, e);
        }
    }

    private static void RemoveNumber(CommonPost post)
    {
        post.Prefix = post.Prefix.Where(s => s.SnippetType != SnippetType.Counter);
        post.Suffix = post.Suffix.Where(s => s.SnippetType != SnippetType.Counter);
    }

    /// <summary>
    /// Composes the whole message into posts, which are either all numbered or all not.
    ///
    /// NB. If this raises an error, <paramref name="posts"/> holds the posts before the problem.
    /// </summary>
    private void ComposePosts(List<CommonPost> posts, List<SocialSnippet> message, List<SocialSnippet> tags, bool numbered)
    {
        for (var index = 0; index < message.Count; index++)
        {
            if (message[index].SnippetType != SnippetType.Break)
            {
                KeepTogether(posts, message, index);
                AddSnippet(posts, message[index], tags, numbered);
            }
            else if (posts.LastOrDefault() is { } finished)
            {
                finished.MarkedComplete = true;
            }
        }
        // tags are content too, even with no message to go with them
        if (posts.Count == 0 && tags.Count > 0 && (ThreadRules.TagsOnFirstPost || ThreadRules.TagsOnAllPosts))
        {
            posts.Add(CreateNewPost(0, tags, numbered));
        }
        UpliftPostImages(posts);
        ArrangePostImages(posts, tags, numbered);
    }

    /// <summary>
    /// Finishes the last post if it has no room for both a snippet and those joined to it, eg. a link and its full stop.
    /// </summary>
    private static void KeepTogether(List<CommonPost> posts, List<SocialSnippet> message, int index)
    {
        if (message[index].NoSpaceBefore) { return; }
        var joined = message.Skip(index + 1).TakeWhile(snippet => snippet.NoSpaceBefore).ToList();
        if (joined.Count > 0 && posts.LastOrDefault() is { } current && !current.Fits([message[index], .. joined]))
        {
            current.MarkedComplete = true;
        }
    }

    private static void UpliftPostImages(IEnumerable<CommonPost> posts)
    {
        foreach (var post in posts)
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

    private void ArrangePostImages(List<CommonPost> posts, IEnumerable<SocialSnippet> tags, bool numbered)
    {
        // a post given surplus images is checked in its turn
        for (var index = 0; index < posts.Count; index++)
        {
            if (posts[index].Images.Count > ThreadRules.MaxImagesPerPost)
            {
                MoveSurplusImages(posts, index, tags, numbered);
            }
        }
    }

    /// <summary>
    /// Takes the images a post can't hold, and drops them or moves them to the post after it.
    /// </summary>
    private void MoveSurplusImages(List<CommonPost> posts, int index, IEnumerable<SocialSnippet> tags, bool numbered)
    {
        var post = posts[index];
        var surplus = post.Images.Skip(ThreadRules.MaxImagesPerPost).ToList();
        post.Images = post.Images.Take(ThreadRules.MaxImagesPerPost).ToList();
        if (ThreadRules.ImageOverflowRule == ImageOverflowRule.DropImages) { return; }

        var next = index + 1;
        if (ThreadRules.ImageOverflowRule == ImageOverflowRule.OverflowInsertNewPost || next == posts.Count)
        {
            posts.Add(CreateImageOverflowPost(next, tags, numbered));
        }

        // these come before the next post's own images
        posts[next].Images = [.. surplus, .. posts[next].Images];
    }

    /// <summary>
    /// A post to hold surplus images, numbered and tagged like any other.
    /// </summary>
    private CommonPost CreateImageOverflowPost(int index, IEnumerable<SocialSnippet> tags, bool numbered)
    {
        var post = CreateNewPost(index, tags, numbered);
        post.Message = [new SocialSnippet(ThreadRules.ImageOverflowText)];
        return post;
    }

    /// <summary>
    /// Adds a snippet to the end of the thread, continuing into new posts as needed.
    ///
    /// NB. A new post joins <paramref name="posts"/> only once it has content, so the thread never holds a blank one.
    /// </summary>
    private void AddSnippet(List<CommonPost> posts, SocialSnippet snippet, IEnumerable<SocialSnippet> tags, bool numbered)
    {
        var remaining = posts.LastOrDefault() is { MarkedComplete: false } current
            ? AddToStartedPost(current, snippet)
            : snippet;

        // each pass takes some of the snippet into a new post, or raises an error
        while (remaining != null)
        {
            if (ThreadRules.ImageOverflowRule == ImageOverflowRule.OverflowInsertNewPost)
            {
                // posts for surplus images go in before the next post is numbered
                UpliftPostImages(posts.TakeLast(1));
                ArrangePostImages(posts, tags, numbered);
            }

            var post = CreateNewPost(posts.Count, tags, numbered);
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
            post.Add(snippet);
            return null;
        }
        if (!snippet.MayDivide) { return snippet; }

        var (first, rest) = snippet.Divide(post.MessageSpace, PostRules);
        if (first == null) { return snippet; }

        post.Add(first);
        return rest;
    }

    /// <summary>
    /// Adds as much of a snippet as fits into a post that has no content yet, cutting it if it must.
    /// </summary>
    /// <returns>What's left for later posts, or null if nothing is.</returns>
    private SocialSnippet? AddToEmptyPost(CommonPost post, SocialSnippet snippet)
    {
        var (first, rest) = post.Fits(snippet) ? (snippet, null) : CutForEmptyPost(snippet, post.MessageSpace);
        post.Add(first);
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
        var wordLength = PostRules.Count(null, word);
        if (wordLength <= space || word.ToUri()?.UriIsHttp() != true) { return snippet.SplitWord(space, PostRules); }

        var (address, afterAddress) = snippet.SplitWord(wordLength, PostRules);
        var link = new SocialSnippet(word, SnippetType.Link, word, address.Images);
        return (ShortenLink(link, space), afterAddress);
    }

    /// <summary>
    /// Shortens the text a link shows, keeping where it leads.
    ///
    /// NB. If the network shows the address too, the whole address has to fit.
    /// </summary>
    private SocialSnippet ShortenLink(SocialSnippet link, int space)
    {
        if (!PostRules.ShowLinkUrls) { return link.Truncate(space, PostRules); }

        var shown = link.Compose(PostRules);
        var length = PostRules.Count(link, shown);
        if (length <= space) { return link; }
        if (link.Text == null || shown == link.Reference) { throw SocialSnippet.TooLarge(); }

        var addressLength = length - PostRules.Count(link, link.Text);
        return link.Truncate(space - addressLength, PostRules);
    }

    private CommonPost CreateNewPost(int index, IEnumerable<SocialSnippet> tags, bool numbered)
    {
        var prefixSnippets = new IEnumerable<SocialSnippet>[] {
            numbered && ThreadRules.PostCounterPrefix ? new[] { CreatePostCounter(index) } : []
        }.SelectMany(ss => ss);

        var suffixSnippets = new IEnumerable<SocialSnippet>[]
        {
            numbered && ThreadRules.PostCounterSuffix ? new[] { CreatePostCounter(index) } : [],
            ThreadRules.TagsOnAllPosts || (ThreadRules.TagsOnFirstPost && index == 0) ? tags : [],
        }.SelectMany(ss => ss);

        var post = new CommonPost(index, PostRules) { Prefix = prefixSnippets, Suffix = suffixSnippets };

        if (post.MessageSpace <= PostRules.WordSpace.Length + PostRules.MinAcceptableSpace)
        {
            throw new InvalidOperationException($"Insufficient space for text in post {index + 1}. Use fewer or shorter tags, or a higher MaxLength if the network allows it.");
        }

        return post;
    }
}
