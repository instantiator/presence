using Presence.Posting.Lib.Connections;
using Presence.Posting.Lib.DTO;
using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.Networks;

namespace Presence.Posting.Console;

/// <summary>
/// Posts to each account the thread that was composed for its network.
/// </summary>
internal static class ThreadPoster
{
    /// <summary>
    /// Posts to every account, or to none of them if any can't connect. It's then safe to fix the problem and try again.
    /// </summary>
    /// <returns>The result for each account, or only for those that couldn't connect.</returns>
    public static async Task<List<ThreadPostSummary>> PostToAllAsync(IReadOnlyList<INetworkConnection> connections, Dictionary<SocialNetwork, ComposedThread> threads)
    {
        var failures = await ConnectAsync(connections.Where(connection => threads.ContainsKey(connection.Network)));
        if (failures.Count > 0)
        {
            System.Console.Error.WriteLine("Error: Nothing was posted, because not every account could connect.");
            return failures;
        }

        var summaries = new List<ThreadPostSummary>();
        foreach (var connection in connections)
        {
            summaries.Add(await PostAsync(connection, threads));
        }
        return summaries;
    }

    /// <returns>A summary for each account that couldn't connect.</returns>
    private static async Task<List<ThreadPostSummary>> ConnectAsync(IEnumerable<INetworkConnection> connections)
    {
        var failures = new List<ThreadPostSummary>();
        foreach (var connection in connections)
        {
            try
            {
                if (!await connection.ConnectAsync()) { throw new InvalidOperationException("The account could not connect."); }
            }
            catch (Exception e)
            {
                failures.Add(Failure(connection, e));
            }
        }
        return failures;
    }

    private static async Task<ThreadPostSummary> PostAsync(INetworkConnection connection, Dictionary<SocialNetwork, ComposedThread> threads)
    {
        try
        {
            if (!threads.TryGetValue(connection.Network, out var thread))
            {
                throw new KeyNotFoundException($"No thread was formatted for {connection.Network}. Add it to --networks when formatting, or remove this account.");
            }
            var references = await connection.PostAsync(thread.Posts);
            return new ThreadPostSummary
            {
                AccountPrefix = connection.Prefix,
                Network = connection.Network,
                PostReferences = references.Select(r => r.NetworkReferences),
                Posts = references.Count(),
                Success = true
            };
        }
        catch (Exception e)
        {
            return Failure(connection, e);
        }
    }

    private static ThreadPostSummary Failure(INetworkConnection connection, Exception e) => new()
    {
        AccountPrefix = connection.Prefix,
        Network = connection.Network,
        Success = false,
        Exception = e
    };
}
