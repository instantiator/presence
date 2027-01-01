using System.Globalization;
using Presence.Posting.Lib.Connections;
using Presence.Posting.Lib.DTO;
using Presence.SocialFormat.Lib.Config;
using Presence.SocialFormat.Lib.DTO;

namespace Presence.Posting.Console;

/// <summary>
/// Posts to each account the thread that was composed for it, or for its network.
/// </summary>
internal static class ThreadPoster
{
    /// <summary>
    /// Posts to every account that can connect.
    ///
    /// Unless <paramref name="allowPartial"/> is set, nothing is posted if any can't. It's then safe to fix the problem and try again.
    /// </summary>
    /// <returns>The result for each account, or only for those that couldn't connect if nothing was posted.</returns>
    public static async Task<List<ThreadPostSummary>> PostToAllAsync(IReadOnlyList<INetworkConnection> connections, ThreadCompositionResponse threads, AccountSettings settings, bool allowPartial, CancellationToken cancellationToken)
    {
        var failures = await ConnectAsync(connections.Where(connection => threads.ThreadFor(connection.Prefix, connection.Network) != null), cancellationToken);
        if (failures.Count > 0 && !allowPartial)
        {
            System.Console.Error.WriteLine("Error: Nothing was posted, because not every account could connect. Use --allow-partial to post to those that can.");
            return failures.Values.ToList();
        }

        var summaries = new List<ThreadPostSummary>();
        foreach (var connection in connections)
        {
            var summary = failures.GetValueOrDefault(connection) ?? await PostAsync(connection, threads, settings, cancellationToken);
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

    private static async Task<ThreadPostSummary> PostAsync(INetworkConnection connection, ThreadCompositionResponse threads, AccountSettings settings, CancellationToken cancellationToken)
    {
        List<NetworkPostNotification> warnings = [];
        try
        {
            var thread = threads.ThreadFor(connection.Prefix, connection.Network)
                ?? throw new KeyNotFoundException(NoThread(connection));
            warnings = FindUnusedSettings(connection, threads, settings);
            var references = await connection.PostAsync(thread.Posts, cancellationToken);
            return new ThreadPostSummary
            {
                AccountPrefix = connection.Prefix,
                Network = connection.Network,
                PostReferences = references.Select(r => r.NetworkReferences),
                Posts = references.Count(),
                Notifications = warnings.Concat(references.SelectMany(r => r.Notifications)),
                Success = true
            };
        }
        catch (Exception e)
        {
            return Failure(connection, e, warnings);
        }
    }

    /// <summary>The error for an account whose network has no thread.</summary>
    public static string NoThread(INetworkConnection connection)
        => $"No thread was formatted for {connection.Network}. Add it to --networks when formatting, or remove this account.";

    /// <summary>
    /// Warns about each setting that only affects formatting, if the thread wasn't formatted with the same value.
    ///
    /// NB. It shows values, which is safe as <see cref="AccountSettings.ForThread"/> leaves out credentials.
    /// </summary>
    public static List<NetworkPostNotification> FindUnusedSettings(INetworkConnection connection, ThreadCompositionResponse threads, AccountSettings settings)
    {
        var given = settings.ForThread(connection.Prefix, connection.Network);
        var formattedWith = new AccountSettings(threads.Settings ?? []).ForThread(connection.Prefix, connection.Network);
        return SettingTypes.For(connection.Network)
            .Where(type => type.IsForFormatting && given.ContainsKey(type.Name))
            .Where(type => !IsSame(given[type.Name], formattedWith.GetValueOrDefault(type.Name)))
            .Select(type => new NetworkPostNotification
            {
                Message = formattedWith.TryGetValue(type.Name, out var used)
                    ? $"{type.Name} is {given[type.Name]} here, but the thread was formatted with {used}. It only affects formatting, so to change it, give it to the formatting tool."
                    : $"{type.Name} only affects formatting, and the thread was formatted without it. Give it to the formatting tool instead.",
                NotificationType = NetworkPostNotificationType.Setting,
                Severity = NetworkPostNotificationSeverity.Warning
            })
            .ToList();
    }

    /// <summary>Whether two values mean the same, eg. <c>0300</c> and <c>300</c>, or <c>True</c> and <c>true</c>.</summary>
    private static bool IsSame(string value, string? other)
        => int.TryParse(value, CultureInfo.InvariantCulture, out var number) && int.TryParse(other, CultureInfo.InvariantCulture, out var otherNumber)
            ? number == otherNumber
            : value.Equals(other, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Describes an error, and any posts that were sent before it.
    /// </summary>
    private static ThreadPostSummary Failure(INetworkConnection connection, Exception e, IEnumerable<NetworkPostNotification>? warnings = null)
    {
        var posted = (e as ThreadPostingException)?.Posted;
        return new()
        {
            AccountPrefix = connection.Prefix,
            Network = connection.Network,
            PostReferences = posted?.Select(r => r.NetworkReferences),
            Posts = posted?.Count,
            Notifications = posted == null ? null : (warnings ?? []).Concat(posted.SelectMany(r => r.Notifications)),
            Success = false,
            Exception = e
        };
    }
}
