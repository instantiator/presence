using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Post;

namespace Presence.SocialFormat.Lib.Thread.Composition;

/// <summary>
/// Divides a message into posts that suit one social network.
///
/// <see cref="ComposerFactory"/> has one for each network. For rules of your own, use <see cref="SimpleThreadComposer"/>.
/// </summary>
public interface IThreadComposer
{
    /// <summary>Says which network this composes for.</summary>
    ThreadComposerIdentity Identity { get; }

    /// <summary>How each post is written.</summary>
    PostRenderRules PostRules { get; }

    /// <summary>How posts are arranged into a thread.</summary>
    ThreadCompositionRules ThreadRules { get; }

    /// <summary>
    /// Composes a thread.
    ///
    /// NB. This doesn't raise an error if the message can't be made to fit. Check <see cref="ComposedThread.Success"/>.
    /// </summary>
    ComposedThread Compose(ThreadCompositionRequest request);
}
