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
    /// Posts to every account that can connect.
    ///
    /// Unless <paramref name="allowPartial"/> is set, nothing is posted if any can't. It's then safe to fix the problem and try again.
    /// </summary>
    /// <returns>The result for each account, or only for those that couldn't connect if nothing was posted.</returns>
    public static async Task<List<ThreadPostSummary>> PostToAllAsync(IReadOnlyList<INetworkConnection> connections, Dictionary<SocialNetwork, ComposedThread> threads, bool allowPartial, CancellationToken cancellationToken)
    {
        var failures = await ConnectAsync(connections.Where(connection => threads.ContainsKey(connection.Network)), cancellationToken);
        if (failures.Count > 0 && !allowPartial)
        {
            System.Console.Error.WriteLine("Error: Nothing was posted, because not every account could connect. Use --allow-partial to post to those that can.");
            return failures.Values.ToList();
        }

        var summaries = new List<ThreadPostSummary>();
        foreach (var connection in connections)
        {
            var summary = failures.GetValueOrDefault(connection) ?? await PostAsync(connection, threads, cancellationToken);
            foreach (var notification in summary.Notifications ?? [])
            {
                System.Console.Error.WriteLine($"{notification.Severity}: {summary.AccountPrefix} {summary.Network}: {notification.Message}");
            }
            summaries.Add(summary);
        }
        return summaries;
    }

    /// <returns>A summary for each account that couldn't connect.</returns>
    private static async Task<Dictionary<INetworkConnection, ThreadPostSummary>> ConnectAsync(IEnumerable<INetworkConnection> connections, CancellationToken cancellationToken)
    {
        var failures = new Dictionary<INetworkConnection, ThreadPostSummary>();
        foreach (var connection in connections)
        {
            try
            {
                if (!await connection.ConnectAsync(cancellationToken)) { throw new InvalidOperationException("The account could not connect."); }
            }
            catch (Exception e)
            {
                failures[connection] = Failure(connection, e);
            }
        }
        return failures;
    }

    private static async Task<ThreadPostSummary> PostAsync(INetworkConnection connection, Dictionary<SocialNetwork, ComposedThread> threads, CancellationToken cancellationToken)
    {
        try
        {
            if (!threads.TryGetValue(connection.Network, out var thread))
            {
                throw new KeyNotFoundException($"No thread was formatted for {connection.Network}. Add it to --networks when formatting, or remove this account.");
            }
            var references = await connection.PostAsync(thread.Posts, cancellationToken);
            return new ThreadPostSummary
            {
                AccountPrefix = connection.Prefix,
                Network = connection.Network,
                PostReferences = references.Select(r => r.NetworkReferences),
                Posts = references.Count(),
                Notifications = references.SelectMany(r => r.Notifications),
                Success = true
            };
        }
        catch (Exception e)
        {
            return Failure(connection, e);
        }
    }

    /// <summary>
    /// Describes an error, and any posts that were sent before it.
    /// </summary>
    private static ThreadPostSummary Failure(INetworkConnection connection, Exception e)
    {
        var posted = (e as ThreadPostingException)?.Posted;
        return new()
        {
            AccountPrefix = connection.Prefix,
            Network = connection.Network,
            PostReferences = posted?.Select(r => r.NetworkReferences),
            Posts = posted?.Count,
            Notifications = posted?.SelectMany(r => r.Notifications),
            Success = false,
            Exception = e
        };
    }
}
