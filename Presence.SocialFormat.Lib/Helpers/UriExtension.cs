using System.Net;
using MimeTypes;
using Presence.SocialFormat.Lib.Constants;

namespace Presence.SocialFormat.Lib.Helpers;

public struct UriMetadata
{
    public required Uri Uri { get; init; }
    public required bool IsImage { get; init; }
    public required bool IsHttp { get; init; }
    public required bool IsFile { get; init; }
    public required bool Exists { get; init; }
    public required string? MimeType { get; init; }
}

public static class UriExtension
{
    /// <summary>Shared, as a client for each request can exhaust connections. Renewing them notices when a site moves.</summary>
    private static readonly HttpClient Http = new(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) });

    public static Uri? ToUri(this string? str)
    {
        if (string.IsNullOrWhiteSpace(str)) { return null; }
        if (str.StartsWith("file:", StringComparison.OrdinalIgnoreCase))
        {
            // detect and adjust for relative paths
            var path = str.Substring("file:".Length).TrimStart('/');
            if (File.Exists(path))
            {
                var absolute = Path.GetFullPath(path);
                str = $"file://{absolute}";
            }
        }
        Uri.TryCreate(str, UriKind.Absolute, out var result);
        return result;
    }

    /// <summary>
    /// Looks up what a file or web address leads to.
    /// </summary>
    /// <exception cref="HttpRequestException">The site didn't answer.</exception>
    public static async Task<UriMetadata> GetMetadataAsync(this Uri uri, CancellationToken cancellationToken = default)
    {
        var exists = uri.UriIsFile() && File.Exists(uri.LocalPath);
        string? mimeType = null;
        if (uri.UriIsHttp())
        {
            using var response = await GetHeadersAsync(uri, cancellationToken);
            // Any other error means that the page may exist, but couldn't be shown
            exists = response.StatusCode is not (HttpStatusCode.NotFound or HttpStatusCode.Gone);
            mimeType = response.IsSuccessStatusCode ? response.Content.Headers.ContentType?.MediaType : null;
        }
        mimeType ??= MimeTypeMap.GetMimeType(Path.GetExtension(uri.AbsolutePath));

        return new UriMetadata
        {
            Uri = uri,
            IsImage = mimeType.StartsWith("image/", StringComparison.OrdinalIgnoreCase)
                || UriConstants.ImageExtensions.Any(extension => uri.AbsolutePath.EndsWith(extension, StringComparison.OrdinalIgnoreCase)),
            IsHttp = uri.UriIsHttp(),
            IsFile = uri.UriIsFile(),
            Exists = exists,
            MimeType = mimeType
        };
    }

    /// <summary>
    /// Asks a site about a page, without reading its content. Some sites refuse HEAD, so GET is tried too.
    /// </summary>
    private static async Task<HttpResponseMessage> GetHeadersAsync(Uri uri, CancellationToken cancellationToken)
    {
        try
        {
            using var request = new HttpRequestMessage(HttpMethod.Head, uri);
            var response = await Http.SendAsync(request, cancellationToken);
            if (response.IsSuccessStatusCode) { return response; }

            response.Dispose();
            return await Http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException && !cancellationToken.IsCancellationRequested)
        {
            throw new HttpRequestException($"Could not reach {uri}: {e.Message}", e);
        }
    }

    public static bool UriIsHttp(this Uri uri) => uri.Scheme == "http" || uri.Scheme == "https";
    public static bool UriIsFile(this Uri uri) => uri.IsFile || uri.Scheme == "file";

    /// <summary>
    /// Opens a file, or the content of a web address.
    /// </summary>
    public static async Task<Stream> GetStreamAsync(this Uri uri, CancellationToken cancellationToken = default)
        => uri.UriIsFile() ? File.OpenRead(uri.LocalPath) : await Http.GetStreamAsync(uri, cancellationToken);
}
