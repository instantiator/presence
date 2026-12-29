using System.Diagnostics.CodeAnalysis;
using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Connections;

/// <summary>
/// A connection to an account on a social network.
///
/// To support a network, implement the abstract members. If it limits how often you can post, also set
/// <see cref="MinInterval"/>, and call <see cref="RateLimitAsync"/> before each request that it limits.
/// </summary>
public abstract class AbstractNetworkConnection : INetworkConnection
{
    private long? lastRequest;

    [SetsRequiredMembers]
    protected AbstractNetworkConnection(INetworkAccount account)
    {
        Account = account;
    }

    public required INetworkAccount Account { get; init; }
    public SocialNetwork Network => Account.SocialNetwork;
    public string Prefix => Account.AccountPrefix;
    public abstract bool Connected { get; }

    /// <summary>
    /// The shortest time to leave between requests.
    /// </summary>
    protected virtual TimeSpan MinInterval => TimeSpan.Zero;

    /// <summary>
    /// Replaces the passing of time, for testing.
    /// </summary>
    internal TimeProvider Time { get; init; } = TimeProvider.System;

    public async Task<bool> ConnectAsync(CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var (valid, errors) = Account.Validate();
        if (!valid) { throw new ArgumentException(string.Join(", ", errors)); }
        return await ConnectImplementationAsync(Account, cancellationToken);
    }

    /// <summary>
    /// Waits until <see cref="MinInterval"/> has passed since the last request that called this. The first never waits.
    /// </summary>
    protected async Task RateLimitAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (lastRequest is { } last)
        {
            var wait = MinInterval - Time.GetElapsedTime(last);
            if (wait > TimeSpan.Zero) { await Task.Delay(wait, Time, cancellationToken); }
        }
        lastRequest = Time.GetTimestamp();
    }

    /// <summary>
    /// The value of a credential that the connection can't do without.
    /// </summary>
    protected string RequireCredential(NetworkCredentialType type)
        => Account.TryGetValue(type, out var value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new ArgumentException($"Missing credential: {type}");

    protected static InvalidOperationException NotConnected() => new("Not connected: call ConnectAsync first");

    protected abstract Task<bool> ConnectImplementationAsync(INetworkAccount account, CancellationToken cancellationToken);

    public Task DisconnectAsync() => DisconnectImplementationAsync();

    protected abstract Task DisconnectImplementationAsync();

    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync();
        GC.SuppressFinalize(this);
    }

    public abstract Task<INetworkPostReference> PostAsync(CommonPost post, INetworkPostReference? replyTo = default, CancellationToken cancellationToken = default);

    public async Task<IEnumerable<INetworkPostReference>> PostAsync(IEnumerable<CommonPost> thread, CancellationToken cancellationToken = default)
    {
        var posts = thread.ToList();
        var posted = new List<INetworkPostReference>();
        try
        {
            foreach (var post in posts)
            {
                cancellationToken.ThrowIfCancellationRequested();
                posted.Add(await PostAsync(post, posted.LastOrDefault(), cancellationToken));
            }
            return posted;
        }
        catch (Exception e)
        {
            throw new ThreadPostingException(posted, posts.Count, e);
        }
    }

    public abstract Task<bool> DeletePostAsync(INetworkPostReference reference, CancellationToken cancellationToken = default);
}
