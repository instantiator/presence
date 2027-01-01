using System.Globalization;
using Presence.SocialFormat.Lib.Config;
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

    private AccountSettings? settings;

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
    /// Uses accounts' settings. An account gets a thread of its own if its settings change how it looks, eg. <c>MaxLength</c>.
    ///
    /// Those for posting are kept in <see cref="ThreadCompositionResponse.Settings"/>, without any credentials.
    /// </summary>
    public ThreadBuilder WithSettings(AccountSettings settings)
    {
        this.settings = settings;
        return this;
    }

    /// <summary>
    /// Composes the thread for each network, and for each account that needs its own.
    ///
    /// NB. This doesn't raise an error if a thread can't be composed, eg. if its tags fill a whole post.
    /// Check <see cref="ThreadCompositionResponse.FullSuccess"/> before you use the threads.
    /// </summary>
    /// <exception cref="ArgumentException">There are no networks, or one was given more than once, or a setting isn't valid.</exception>
    public ThreadCompositionResponse Build()
    {
        if (Composers.Count == 0) { throw new ArgumentException("No composers specified."); }
        var repeated = Composers.CountBy(composer => composer.Identity.Network).Where(count => count.Value > 1).Select(count => count.Key).ToList();
        if (repeated.Count > 0) { throw new ArgumentException($"Each network can be given only once, but these are repeated: {string.Join(", ", repeated)}"); }

        var request = new ThreadCompositionRequest() { Title = Title, Message = Message, Tags = Tags };
        var threadSettings = new Dictionary<string, string>();
        var accountThreads = new Dictionary<string, Dictionary<SocialNetwork, ComposedThread>>();
        foreach (var account in settings?.Accounts ?? [])
        {
            var own = new Dictionary<SocialNetwork, ComposedThread>();
            foreach (var composer in Composers)
            {
                var network = composer.Identity.Network;
                var found = settings!.ForThread(account, network);
                foreach (var (name, value) in found) { threadSettings[SettingName.Start(account, network) + name] = value; }
                if (ForAccount(composer, found) is { } accountComposer) { own[network] = accountComposer.Compose(request); }
            }
            if (own.Count > 0) { accountThreads[account] = own; }
        }

        return new ThreadCompositionResponse
        {
            Threads = Composers.ToDictionary(composer => composer.Identity.Network, composer => composer.Compose(request)),
            AccountThreads = accountThreads.Count > 0 ? accountThreads : null,
            Settings = threadSettings.Count > 0 ? threadSettings : null
        };
    }

    /// <summary>
    /// Changes the network's rules to suit an account's settings. To support another setting, change a rule here, and mark it as <see cref="SettingType.IsForFormatting"/>.
    /// </summary>
    /// <returns>The composer, or null if the account has no settings that change how its threads look.</returns>
    private static SimpleThreadComposer? ForAccount(IThreadComposer usual, Dictionary<string, string> settings)
    {
        var network = usual.Identity.Network;
        if (!SettingTypes.For(network).Any(type => type.IsForFormatting && settings.ContainsKey(type.Name))) { return null; }

        var (threadRules, postRules) = (usual.ThreadRules, usual.PostRules);
        if (settings.TryGetValue(SettingTypes.MaxLength, out var maxLength))
        {
            postRules = postRules with { MaxLength = int.Parse(maxLength, CultureInfo.InvariantCulture) };
        }
        if (settings.TryGetValue(SettingTypes.TagsOnAllPosts, out var tagsOnAllPosts))
        {
            // the first post always has them, even on a network that relies on the rule for all posts
            threadRules = threadRules with { TagsOnAllPosts = bool.Parse(tagsOnAllPosts), TagsOnFirstPost = true };
        }
        if (settings.TryGetValue(SettingTypes.PostNumbers, out var postNumbers) && !bool.Parse(postNumbers))
        {
            threadRules = threadRules with { PostCounterPrefix = false, PostCounterSuffix = false };
        }
        return new(network, threadRules, postRules);
    }
}
