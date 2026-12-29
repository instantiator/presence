using System.Net;
using System.Net.Mime;
using MimeTypes;
using Presence.SocialFormat.Lib.Constants;

namespace Presence.SocialFormat.Lib.Helpers;

/// <summary>What a file or web address leads to.</summary>
public struct UriMetadata
{
    /// <summary>What was looked up. If a site redirects, this is still the original address.</summary>
    public required Uri Uri { get; init; }
    /// <summary>Whether it leads to an image, going by its type or its file extension.</summary>
    public required bool IsImage { get; init; }
    /// <summary>Whether it is a web address: http or https.</summary>
    public required bool IsHttp { get; init; }
    /// <summary>Whether it is the address of a file on this computer.</summary>
    public required bool IsFile { get; init; }
    /// <summary>False if the file is missing, or the site says that the page is. Other errors from a site count as true.</summary>
    public required bool Exists { get; init; }
    /// <summary>The type of content, eg. <c>image/png</c>. This is what the site says, or a guess from the file extension.</summary>
    public required string? MimeType { get; init; }
}

/// <summary>Reads and looks up the addresses of links and images.</summary>
public static class UriExtension
{
    /// <summary>Shared, as a client for each request can exhaust connections. Renewing them notices when a site moves.</summary>
    private static readonly HttpClient Http = new(new SocketsHttpHandler { PooledConnectionLifetime = TimeSpan.FromMinutes(5) });

    /// <summary>
    /// Reads a complete address, such as <c>https://example.com</c>.
    ///
    /// The address of a file may be relative to the current folder, eg. <c>file:images/icon.png</c>, if the file exists.
    /// </summary>
    /// <returns>The address, or null if it isn't valid.</returns>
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
            // Some sites say this of every file, so the extension is a better guess
            if (mimeType == MediaTypeNames.Application.Octet) { mimeType = null; }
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

    /// <summary>Whether this is a web address: http or https.</summary>
    public static bool UriIsHttp(this Uri uri) => uri.Scheme == "http" || uri.Scheme == "https";

    /// <summary>Whether this is the address of a file on this computer.</summary>
    public static bool UriIsFile(this Uri uri) => uri.IsFile || uri.Scheme == "file";

    /// <summary>
    /// Opens a file, or the content of a web address. Dispose the stream when you've read it.
    /// </summary>
    /// <exception cref="IOException">The file couldn't be opened.</exception>
    /// <exception cref="HttpRequestException">The site didn't answer, or refused.</exception>
    public static async Task<Stream> GetStreamAsync(this Uri uri, CancellationToken cancellationToken = default)
        => uri.UriIsFile() ? File.OpenRead(uri.LocalPath) : await Http.GetStreamAsync(uri, cancellationToken);
}
