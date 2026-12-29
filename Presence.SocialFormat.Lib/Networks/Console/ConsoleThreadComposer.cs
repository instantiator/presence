using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Thread.Composition;

namespace Presence.SocialFormat.Lib.Networks.Console;

/// <summary>Composes threads to print to the console, for testing. Its posts are short, so that threads are easy to try out.</summary>
public class ConsoleThreadComposer : SimpleThreadComposer
{
    /// <summary>Creates a composer, with the rules from <see cref="SimpleThreadComposer"/> unless you give others.</summary>
    /// <param name="threadRules">Replaces the default rules for the thread. Leave out to keep them.</param>
    /// <param name="postRules">Replaces the default rules for each post. Leave out to keep them.</param>
    /// <param name="counterCreator">Writes the number of each post. Leave out for the default style.</param>
    public ConsoleThreadComposer(ThreadCompositionRules? threadRules = null, PostRenderRules? postRules = null, ICounterCreator? counterCreator = null) : base(
            SocialNetwork.Console,
            threadRules ?? SimpleThreadCompositionRules,
            postRules ?? SimplePostRenderRules,
            counterCreator)
    {
    }
}