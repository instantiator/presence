using Presence.SocialFormat.Lib.Networks;

namespace Presence.SocialFormat.Lib.Thread.Composition;

/// <summary>Says which composer made a thread.</summary>
public class ThreadComposerIdentity
{
    /// <summary>The network that the composer is for.</summary>
    public SocialNetwork Network { get; init; }
}
