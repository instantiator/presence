using Presence.SocialFormat.Lib.Networks;

namespace Presence.SocialFormat.Lib.Thread.Composition;

/// <summary>Says which composer made a thread.</summary>
public class ThreadComposerIdentity
{
    /// <summary>Where its threads can be posted.</summary>
    public SocialNetwork Network { get; init; }
}
