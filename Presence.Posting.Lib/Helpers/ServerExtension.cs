using Presence.Posting.Lib.Constants;

namespace Presence.Posting.Lib.Helpers;

internal static class ServerExtension
{
    /// <summary>The address of a server, which can be given with or without <c>https://</c>.</summary>
    /// <param name="server">The server's name or address.</param>
    /// <param name="example">A server to suggest in the error.</param>
    /// <exception cref="ArgumentException">It isn't an https address.</exception>
    internal static Uri ToServerUri(this string server, string example)
        => Uri.TryCreate(server.Contains("://") ? server : $"https://{server}", UriKind.Absolute, out var address) && address.Scheme == Uri.UriSchemeHttps
            ? address
            : throw new ArgumentException($"Invalid credential: {NetworkCredentialType.Server}. It should be the name of a server, eg. {example}");
}
