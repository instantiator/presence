using Presence.SocialFormat.Lib.Networks;

namespace Presence.SocialFormat.Lib.DTO;

/// <summary>The threads composed for a request: one for each social network.</summary>
public class ThreadCompositionResponse
{
    /// <summary>Whether the thread for every network was composed. If not, find out why from each <see cref="ComposedThread"/>.</summary>
    public bool FullSuccess => Threads != null && Threads.All(t => t.Value.Success);

    /// <summary>The thread for each network, including any that couldn't be composed.</summary>
    public required Dictionary<SocialNetwork, ComposedThread> Threads { get; init; }
}
