using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Thread.Composition;

namespace Presence.SocialFormat.Lib.Thread.Builder;

/// <summary>
/// Builds a thread for one or more social networks. Start here.
///
/// Give it a network and a message, then call <see cref="Build"/>.
/// </summary>
/// <example>
/// <code>
/// var response = new ThreadBuilder(SocialNetwork.AT)
///     .WithMessage(new SocialSnippet("Hello, world!"))
///     .WithTag(new SocialSnippet("Presence", SnippetType.Tag))
///     .Build();
///
/// if (response.FullSuccess)
/// {
///     var posts = response.Threads[SocialNetwork.AT].Posts;
/// }
/// </code>
/// </example>
public class ThreadBuilder
{
    /// <summary>What composes the thread for each network. Usually added with <see cref="WithComposer(SocialNetwork)"/>.</summary>
    public List<IThreadComposer> Composers { get; set; } = new List<IThreadComposer>();

    /// <summary>The text, links and images of the thread, in order. Usually added with <see cref="WithMessage"/>.</summary>
    public List<SocialSnippet> Message { get; set; } = new List<SocialSnippet>();

    /// <summary>Hashtags for the thread. Usually added with <see cref="WithTag"/>.</summary>
    public List<SocialSnippet> Tags { get; set; } = new List<SocialSnippet>();

    /// <summary>A title for the thread, or null to use its first sentence. Usually set with <see cref="WithTitle"/>.</summary>
    public string? Title { get; set; }

    /// <summary>Creates a builder with no networks. Add at least one before you call <see cref="Build"/>.</summary>
    public ThreadBuilder()
    {
    }

    /// <summary>Creates a builder for a network, with its usual rules.</summary>
    /// <exception cref="NotSupportedException">There is no composer for the network.</exception>
    public ThreadBuilder(SocialNetwork network)
    {
        Composers.Add(ComposerFactory.ForNetwork(network));
    }

    /// <summary>Creates a builder for a network, with a composer of your own.</summary>
    public ThreadBuilder(IThreadComposer composer)
    {
        Composers.Add(composer);
    }

    /// <summary>Creates a builder for several networks, with a composer for each.</summary>
    public ThreadBuilder(IEnumerable<IThreadComposer> composers)
    {
        Composers.AddRange(composers);
    }

    /// <summary>Creates a builder for a network, with rules of your own.</summary>
    /// <param name="network">The network that the thread is for.</param>
    /// <param name="threadRules">How to arrange the thread.</param>
    /// <param name="postRules">How to write each post.</param>
    /// <param name="counterCreator">Writes the number of each post. Leave out for the default style.</param>
    public ThreadBuilder(SocialNetwork network, ThreadCompositionRules threadRules, PostRenderRules postRules, ICounterCreator? counterCreator = null)
    {
        Composers.Add(new SimpleThreadComposer(network, threadRules, postRules, counterCreator));
    }

    /// <summary>Adds a network, with its usual rules.</summary>
    /// <exception cref="NotSupportedException">There is no composer for the network.</exception>
    public ThreadBuilder WithComposer(SocialNetwork network)
    {
        Composers.Add(ComposerFactory.ForNetwork(network));
        return this;
    }

    /// <summary>Adds a network, with a composer of your own.</summary>
    public ThreadBuilder WithComposer(IThreadComposer composer)
    {
        Composers.Add(composer);
        return this;
    }

    /// <summary>Adds a network, with rules of your own.</summary>
    /// <param name="network">The network that the thread is for.</param>
    /// <param name="threadRules">How to arrange the thread.</param>
    /// <param name="postRules">How to write each post.</param>
    /// <param name="counterCreator">Writes the number of each post. Leave out for the default style.</param>
    public ThreadBuilder WithComposer(SocialNetwork network, ThreadCompositionRules threadRules, PostRenderRules postRules, ICounterCreator? counterCreator = null)
    {
        Composers.Add(new SimpleThreadComposer(network, threadRules, postRules, counterCreator));
        return this;
    }

    /// <summary>Adds a snippet to the end of the message. Call this again to add more.</summary>
    public ThreadBuilder WithMessage(SocialSnippet snippet)
    {
        Message.Add(snippet);
        return this;
    }

    /// <summary>Adds snippets to the end of the message, in order.</summary>
    public ThreadBuilder WithMessages(IEnumerable<SocialSnippet> snippets)
    {
        Message.AddRange(snippets);
        return this;
    }

    /// <summary>Adds a tag, which should be a snippet with the type <see cref="SnippetType.Tag"/>.</summary>
    public ThreadBuilder WithTag(SocialSnippet snippet)
    {
        Tags.Add(snippet);
        return this;
    }

    /// <summary>Adds tags, which should be snippets with the type <see cref="SnippetType.Tag"/>.</summary>
    public ThreadBuilder WithTags(IEnumerable<SocialSnippet> snippets)
    {
        Tags.AddRange(snippets);
        return this;
    }

    /// <summary>Sets the title, for networks that need one, such as a Discord forum.</summary>
    public ThreadBuilder WithTitle(string title)
    {
        Title = title;
        return this;
    }

    /// <summary>
    /// Uses the title, message and tags from a request, such as one read from markdown.
    ///
    /// NB. This replaces any that you already gave.
    /// </summary>
    public ThreadBuilder WithRequest(ThreadCompositionRequest request)
    {
        Title = request.Title;
        Message = request.Message.ToList();
        Tags = request.Tags.ToList();
        return this;
    }

    /// <summary>
    /// Composes the thread for each network.
    ///
    /// NB. This doesn't raise an error if a thread can't be composed, eg. if its tags fill a whole post.
    /// Check <see cref="ThreadCompositionResponse.FullSuccess"/> before you use the threads.
    /// </summary>
    /// <exception cref="ArgumentException">There are no networks, or one was given more than once.</exception>
    public ThreadCompositionResponse Build()
    {
        if (Composers.Count == 0) { throw new ArgumentException("No composers specified."); }
        var repeated = Composers.CountBy(composer => composer.Identity.Network).Where(count => count.Value > 1).Select(count => count.Key).ToList();
        if (repeated.Count > 0) { throw new ArgumentException($"Each network can be given only once, but these are repeated: {string.Join(", ", repeated)}"); }

        return new ThreadCompositionResponse
        {
            Threads = Composers.ToDictionary(
                composer => composer.Identity.Network,
                composer => composer.Compose(new ThreadCompositionRequest() { Title = Title, Message = Message, Tags = Tags }))
        };
    }
}
