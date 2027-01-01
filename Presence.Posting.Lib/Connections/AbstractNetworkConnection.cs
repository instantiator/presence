using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Config;
using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Thread.Composition;

namespace Presence.Posting.Lib.Connections;

/// <summary>
/// The base for a connection to an account on a social network.
///
/// To support a network, extend this with one public constructor, which accepts your type of account.
/// <see cref="ConnectionFactory"/> finds every connection in this library by itself.
///
/// If the network limits how often you can post, also set <see cref="MinInterval"/>, and call <see cref="RateLimitAsync"/> before each request that it limits.
/// </summary>
public abstract class AbstractNetworkConnection : INetworkConnection
{
    private long? lastRequest;

    /// <summary>Creates a connection. It doesn't connect until you ask it to.</summary>
    protected AbstractNetworkConnection(INetworkAccount account)
    {
        Account = account;
    }

    /// <summary>The account that this connects to, including its credentials.</summary>
    public INetworkAccount Account { get; }

    /// <inheritdoc/>
    public SocialNetwork Network => Account.SocialNetwork;

    /// <inheritdoc/>
    public string Prefix => Account.AccountPrefix;

    /// <inheritdoc/>
    public abstract bool Connected { get; }

    /// <summary>
    /// The shortest time to leave between requests. By default, there's no limit.
    /// </summary>
    protected virtual TimeSpan MinInterval => TimeSpan.Zero;

    /// <summary>
    /// Replaces the passing of time, for testing.
    /// </summary>
    internal TimeProvider Time { get; init; } = TimeProvider.System;

    /// <inheritdoc/>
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
    /// <exception cref="ArgumentException">The credential is missing or blank.</exception>
    protected string RequireCredential(NetworkCredentialType type)
        => Account.TryGetValue(type, out var value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new ArgumentException($"Missing credential: {type}");

    /// <summary>
    /// The value of a setting, without the spaces around it. Null if it isn't given, or is blank.
    ///
    /// If <see cref="SettingTypes"/> lists the values that it can have, it's in lower case, as they can be written in any case.
    /// Otherwise, its capital letters may matter, so they're kept.
    /// </summary>
    protected string? Setting(NetworkCredentialType type)
    {
        if (!Account.TryGetValue(type, out var value) || string.IsNullOrWhiteSpace(value)) { return null; }
        var hasList = SettingTypes.Find(Network, $"{type}")?.Values.Count > 0;
        return hasList ? value.Trim().ToLowerInvariant() : value.Trim();
    }

    /// <summary>
    /// Whether to send a post without an image that the network refuses, as <see cref="NetworkCredentialType.IfImageRefused"/> says.
    ///
    /// NB. Only do so if nothing was posted, or it could appear twice. This is never true for a post with nothing but images.
    /// </summary>
    protected bool MaySkipImages(CommonPost post)
        => Setting(NetworkCredentialType.IfImageRefused) == "skip" && post.Message.Any(snippet => !string.IsNullOrWhiteSpace(snippet.Text));

    /// <summary>Leaves out an image that the network refused, with a warning. Use <see cref="MaySkipImages"/> first.</summary>
    /// <param name="post">The image's post.</param>
    /// <param name="image">The image.</param>
    /// <param name="reason">What the network said.</param>
    /// <param name="warnings">Gains the warning. It should already have one for each of the post's other images that were left out, and nothing else.</param>
    /// <exception cref="InvalidOperationException">No images are left, and the post was only added to hold them.</exception>
    protected static void SkipImage(CommonPost post, CommonPostImage image, string reason, List<NetworkPostNotification> warnings)
    {
        warnings.Add(new()
        {
            Message = $"Image not posted: {image.SourceUrl ?? image.AltText}. {reason}",
            NotificationType = NetworkPostNotificationType.ImageUpload,
            Severity = NetworkPostNotificationSeverity.Warning
        });
        if (warnings.Count == post.Images.Count && post.Message.All(snippet => snippet.Text == ThreadCompositionRules.DefaultImageOverflowText))
        {
            throw new InvalidOperationException($"This post was only for extra images, and none of them could be posted. {string.Join(" ", warnings.Select(warning => warning.Message))}");
        }
    }

    /// <summary>The error to raise if you're asked to do something before connecting.</summary>
    protected static InvalidOperationException NotConnected() => new("Not connected: call ConnectAsync first");

    /// <summary>Connects to the network, once the account is known to have the credentials it needs.</summary>
    /// <param name="account">The same as <see cref="Account"/>.</param>
    /// <param name="cancellationToken">Stops waiting for the network.</param>
    /// <returns>Whether it connected.</returns>
    protected abstract Task<bool> ConnectImplementationAsync(INetworkAccount account, CancellationToken cancellationToken);

    /// <inheritdoc/>
    public Task DisconnectAsync() => DisconnectImplementationAsync();

    /// <summary>
    /// Ends the connection, and releases what it used.
    ///
    /// NB. This is also called when the connection is disposed, even if it never connected.
    /// </summary>
    protected abstract Task DisconnectImplementationAsync();

    /// <summary>Disconnects.</summary>
    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync();
        GC.SuppressFinalize(this);
    }

    /// <inheritdoc/>
    public abstract Task<INetworkPostReference> PostAsync(CommonPost post, INetworkPostReference? replyTo = default, CancellationToken cancellationToken = default);

    /// <inheritdoc/>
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

    /// <inheritdoc/>
    public abstract Task<bool> DeletePostAsync(INetworkPostReference reference, CancellationToken cancellationToken = default);
}
