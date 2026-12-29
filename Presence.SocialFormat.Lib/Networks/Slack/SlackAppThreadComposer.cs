using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Thread.Composition;

namespace Presence.SocialFormat.Lib.Networks.Slack;

/// <summary>Composes threads for a Slack app, with the same rules as for a webhook.</summary>
public class SlackAppThreadComposer : SlackThreadComposer
{
    /// <summary>Creates a composer, with the usual rules for the network unless you give others.</summary>
    /// <param name="threadRules">Replaces the network's usual rules for the thread. Leave out to keep them.</param>
    /// <param name="postRules">Replaces the network's usual rules for each post. Leave out to keep them.</param>
    /// <param name="counterCreator">Writes the number of each post. Leave out for the usual style.</param>
    public SlackAppThreadComposer(ThreadCompositionRules? threadRules = null, PostRenderRules? postRules = null, ICounterCreator? counterCreator = null)
        : base(SocialNetwork.Slack, threadRules, postRules, counterCreator)
    {
    }
}
