using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Connections;

/// <summary>
/// A connection to one account on a social network.
///
/// Get one from <see cref="ConnectionFactory"/>, call <see cref="ConnectAsync"/>, and then post. Dispose it when you've finished.
///
/// To support a network, extend <see cref="AbstractNetworkConnection"/>.
/// </summary>
public interface INetworkConnection : IAsyncDisposable
{
    /// <summary>Where the account is, eg. <see cref="SocialNetwork.AT"/> for Bluesky.</summary>
    public SocialNetwork Network { get; }

    /// <summary>Your own name for the account, eg. <c>TEST1</c>.</summary>
    public string Prefix { get; }

    /// <summary>Whether you can post now.</summary>
    public bool Connected { get; }

    /// <summary>Checks the account's credentials, and signs in if the network needs it. Call this before you post.</summary>
    /// <returns>Whether it connected.</returns>
    /// <exception cref="ArgumentException">A credential is missing, or isn't in the right form.</exception>
    /// <exception cref="System.Security.Authentication.AuthenticationException">The network refused to sign in.</exception>
    /// <exception cref="HttpRequestException">The network couldn't be reached, or wasn't working.</exception>
    public Task<bool> ConnectAsync(CancellationToken cancellationToken = default);

    /// <summary>Ends the connection. You can connect again afterwards. Disposing the connection also does this.</summary>
    public Task DisconnectAsync();

    /// <summary>
    /// Sends one post.
    ///
    /// NB. Cancelling has no effect once the post itself is being sent, as it would be unclear whether it had arrived.
    /// Some networks wait to send a post again after a failure. Cancelling stops that wait, and the error says that the post may have arrived.
    /// </summary>
    /// <param name="post">The post, composed with the rules for this network.</param>
    /// <param name="replyTo">A post on the same network to reply to. Leave out to start a new thread. Webhooks ignore this, except in a Discord forum.</param>
    /// <param name="cancellationToken">Stops waiting, or uploading images.</param>
    /// <returns>Identifies the post on the network.</returns>
    /// <exception cref="InvalidOperationException">You haven't connected.</exception>
    /// <exception cref="ArgumentException">An image can't be found, a link has no address, or a post that needs a title has none.</exception>
    /// <exception cref="HttpRequestException">The network couldn't be reached, or refused the post.</exception>
    public Task<INetworkPostReference> PostAsync(CommonPost post, INetworkPostReference? replyTo = default, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends the posts in order, each as a reply to the one before.
    /// </summary>
    /// <param name="thread">The posts of a thread, composed for this network.</param>
    /// <param name="cancellationToken">Stops after the post that is being sent.</param>
    /// <returns>Identifies each post on the network, in order.</returns>
    /// <exception cref="ThreadPostingException">
    /// Something went wrong, or posting was cancelled. The exception lists the posts that were sent.
    /// </exception>
    public Task<IEnumerable<INetworkPostReference>> PostAsync(IEnumerable<CommonPost> thread, CancellationToken cancellationToken = default);

    /// <summary>Deletes a post that was sent to this account.</summary>
    /// <returns>Whether it was deleted.</returns>
    /// <exception cref="InvalidOperationException">You haven't connected.</exception>
    /// <exception cref="NotSupportedException">The network can't delete posts, as with a Slack webhook.</exception>
    /// <exception cref="HttpRequestException">The network couldn't be reached, or refused.</exception>
    public Task<bool> DeletePostAsync(INetworkPostReference reference, CancellationToken cancellationToken = default);
}
