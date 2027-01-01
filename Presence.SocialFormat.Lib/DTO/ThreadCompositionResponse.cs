using System.Text.Json.Serialization;
using Presence.SocialFormat.Lib.Networks;

namespace Presence.SocialFormat.Lib.DTO;

/// <summary>The threads composed for a request: one for each social network.</summary>
public class ThreadCompositionResponse
{
    /// <summary>Whether every thread was composed. If not, find out why from each <see cref="ComposedThread"/>.</summary>
    public bool FullSuccess => Threads != null && ListThreads().All(t => t.Thread.Success);

    /// <summary>The thread for each network, including any that couldn't be composed.</summary>
    public required Dictionary<SocialNetwork, ComposedThread> Threads { get; init; }

    /// <summary>The threads for accounts whose settings change how theirs look, by account and then by network. Null if there are none.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, Dictionary<SocialNetwork, ComposedThread>>? AccountThreads { get; init; }

    /// <summary>
    /// The accounts' settings, for when the threads are posted, eg. <c>NEWS_Mastodon_Visibility</c>. Null if there are none.
    ///
    /// NB. This never has credentials, as formatted threads are often saved or printed.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public Dictionary<string, string>? Settings { get; init; }

    /// <summary>The thread to post to an account: its own if it has one, or else the network's. Null if there's neither.</summary>
    public ComposedThread? ThreadFor(string account, SocialNetwork network)
        => AccountThreads?.FirstOrDefault(own => own.Key.Equals(account, StringComparison.OrdinalIgnoreCase)).Value?.GetValueOrDefault(network)
            ?? Threads.GetValueOrDefault(network);

    /// <summary>Every thread, and who it's for, eg. <c>Mastodon</c>, or <c>Mastodon (NEWS)</c> for one account.</summary>
    public IEnumerable<(string Name, ComposedThread Thread)> ListThreads()
        => Threads.Select(thread => ($"{thread.Key}", thread.Value))
            .Concat((AccountThreads ?? []).SelectMany(account => account.Value.Select(thread => ($"{thread.Key} ({account.Key})", thread.Value))));
}
