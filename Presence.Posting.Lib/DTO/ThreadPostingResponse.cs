using Presence.SocialFormat.Lib.Networks;

namespace Presence.Posting.Lib.DTO;

/// <summary>What happened when threads were posted, as Presence's posting tool prints it.</summary>
public class ThreadPostingResponse
{
    /// <summary>Whether the whole thread was posted to every account.</summary>
    public bool FullSuccess => Summaries != null && Summaries.All(t => t.Value.All(d => d.Value.Success));

    /// <summary>The result for each account, by its prefix and then by network.</summary>
    public required Dictionary<string, Dictionary<SocialNetwork, ThreadPostSummary>> Summaries { get; init; }
}