using System.Diagnostics.CodeAnalysis;
using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Thread.Composition;

namespace Presence.SocialFormat.Lib.DTO;

/// <summary>
/// A thread that has been composed for one social network.
///
/// NB. Check <see cref="Success"/> before you post it.
/// </summary>
public class ComposedThread
{
    /// <summary>Creates a thread from its properties, as when it's read from JSON.</summary>
    public ComposedThread()
    {
    }

    /// <summary>Creates a thread.</summary>
    /// <param name="identity">The composer that made it.</param>
    /// <param name="posts">The posts, in order.</param>
    /// <param name="success">Whether every part of the thread was composed.</param>
    /// <param name="e">What went wrong, or null.</param>
    [SetsRequiredMembers]
    public ComposedThread(ThreadComposerIdentity identity, IEnumerable<CommonPost> posts, bool success, Exception? e)
    {
        Identity = identity;
        Posts = posts;
        Success = success;
        ExceptionType = e?.GetType().Name;
        ExceptionMessage = e?.Message;
    }

    /// <summary>The composer that made this thread, which says which network it's for.</summary>
    public required ThreadComposerIdentity Identity { get; init; }

    /// <summary>The posts, in order. If composing failed, these are only the posts before the problem.</summary>
    public required IEnumerable<CommonPost> Posts { get; init; }

    /// <summary>Whether every part of the thread was composed.</summary>
    public required bool Success { get; init; }

    /// <summary>The kind of error that stopped the thread from being composed, eg. <c>InvalidOperationException</c>. Null if it succeeded.</summary>
    public string? ExceptionType { get; init; }

    /// <summary>Why the thread couldn't be composed. Null if it succeeded.</summary>
    public string? ExceptionMessage { get; init; }
}
