using System.Diagnostics.CodeAnalysis;
using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Thread.Composition;

namespace Presence.SocialFormat.Lib.DTO;

public class ComposedThread
{
    public ComposedThread()
    {
    }

    [SetsRequiredMembers]
    public ComposedThread(ThreadComposerIdentity identity, IEnumerable<CommonPost> posts, bool success, Exception? e)
    {
        Identity = identity;
        Posts = posts;
        Success = success;
        ExceptionType = e?.GetType().Name;
        ExceptionMessage = e?.Message;
    }

    public required ThreadComposerIdentity Identity { get; init; }
    public required IEnumerable<CommonPost> Posts { get; init; }
    public required bool Success { get; init; }
    public string? ExceptionType { get; init; }
    public string? ExceptionMessage { get; init; }
}