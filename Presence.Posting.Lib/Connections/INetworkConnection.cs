using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Connections;

public interface INetworkConnection : IAsyncDisposable
{
    public SocialNetwork Network { get; }
    public string Prefix { get; }
    public bool Connected { get; }

    /// <exception cref="ArgumentException">A credential is missing or invalid.</exception>
    public Task<bool> ConnectAsync(CancellationToken cancellationToken = default);

    public Task DisconnectAsync();

    /// <summary>
    /// Sends one post.
    ///
    /// NB. Cancelling has no effect once the post itself is being sent, as it would be unclear whether it had arrived.
    /// </summary>
    public Task<INetworkPostReference> PostAsync(CommonPost post, INetworkPostReference? replyTo = default, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends the posts in order, each as a reply to the one before.
    /// </summary>
    /// <exception cref="ThreadPostingException">
    /// Something went wrong, or posting was cancelled. The exception lists the posts that were sent.
    /// </exception>
    public Task<IEnumerable<INetworkPostReference>> PostAsync(IEnumerable<CommonPost> thread, CancellationToken cancellationToken = default);

    public Task<bool> DeletePostAsync(INetworkPostReference reference, CancellationToken cancellationToken = default);
}
