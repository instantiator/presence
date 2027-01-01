namespace Presence.Posting.Lib.Connections;

/// <summary>
/// Raised when a thread is only partly posted, or not at all.
///
/// Sending the whole thread again would repeat the posts in <see cref="Posted"/>, so delete those first, or send only the rest.
///
/// NB. If the network failed while a post was being sent, that post may have arrived without being listed, even if posting was then cancelled.
/// </summary>
/// <param name="posted">The posts that were sent.</param>
/// <param name="total">The number of posts in the thread.</param>
/// <param name="cause">Why posting stopped. If it was cancelled, this is an <see cref="OperationCanceledException"/>.</param>
public class ThreadPostingException(IReadOnlyList<INetworkPostReference> posted, int total, Exception cause)
    : Exception($"Posting stopped after {posted.Count} of {total} posts: {cause.Message}", cause)
{
    /// <summary>
    /// The posts that were sent, in order. Empty if the first post failed.
    /// </summary>
    public IReadOnlyList<INetworkPostReference> Posted { get; } = posted;
}
