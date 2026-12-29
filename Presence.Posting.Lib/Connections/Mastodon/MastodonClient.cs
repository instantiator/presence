using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Authentication;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Presence.Posting.Lib.Connections.Mastodon;

/// <summary>
/// A minimal Mastodon client, covering only the calls Presence needs.
/// See: https://docs.joinmastodon.org/methods/
///
/// NB. The access token mustn't appear in errors.
/// </summary>
internal sealed class MastodonClient : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly HttpClient http;
    private readonly string host;

    /// <param name="server">The server that hosts the account.</param>
    /// <param name="token">Lets this act for the account.</param>
    /// <param name="handler">Replaces the network, for testing.</param>
    public MastodonClient(Uri server, string token, HttpMessageHandler? handler = null)
    {
        host = server.Host;
        // A server that sends us elsewhere isn't the account's own, and the token wouldn't be sent on
        http = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = false }) { BaseAddress = server };
        http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    /// <summary>Checks that the server is a Mastodon server, and accepts the token.</summary>
    /// <exception cref="AuthenticationException">The server refused the token.</exception>
    /// <exception cref="HttpRequestException">The server couldn't be reached, wasn't working, or isn't a Mastodon server.</exception>
    public async Task CheckAccountAsync(CancellationToken cancellationToken)
    {
        try
        {
            await SendAsync<JsonElement>(HttpMethod.Get, "api/v1/accounts/verify_credentials", null, cancellationToken);
        }
        catch (HttpRequestException e) when (e.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
        {
            throw new AuthenticationException(e.Message, e);
        }
        catch (HttpRequestException e) when (e.StatusCode is HttpStatusCode.NotFound or < HttpStatusCode.BadRequest)
        {
            throw NotMastodon(e);
        }
    }

    /// <summary>
    /// Creates a post. This can't be cancelled, as it would be unclear whether the post had been created.
    /// </summary>
    public Task<MastodonStatus> PostAsync(MastodonPost post)
        => SendAsync<MastodonStatus>(HttpMethod.Post, "api/v1/statuses", JsonContent.Create(post, options: JsonOptions), CancellationToken.None);

    public Task DeleteAsync(string id, CancellationToken cancellationToken)
        => SendAsync<JsonElement>(HttpMethod.Delete, $"api/v1/statuses/{Uri.EscapeDataString(id)}", null, cancellationToken);

    /// <summary>Uploads an image. Mastodon may still need to process it, see <see cref="GetMediaAsync"/>.</summary>
    public Task<MastodonMedia> UploadAsync(byte[] data, string mimeType, string altText, CancellationToken cancellationToken)
    {
        var file = new ByteArrayContent(data);
        file.Headers.ContentType = new MediaTypeHeaderValue(mimeType);
        var form = new MultipartFormDataContent { { file, "file", "image" }, { new StringContent(altText), "description" } };
        return SendAsync<MastodonMedia>(HttpMethod.Post, "api/v2/media", form, cancellationToken);
    }

    /// <summary>Asks about an uploaded image, which can be posted once it has an address.</summary>
    public Task<MastodonMedia> GetMediaAsync(string id, CancellationToken cancellationToken)
        => SendAsync<MastodonMedia>(HttpMethod.Get, $"api/v1/media/{Uri.EscapeDataString(id)}", null, cancellationToken);

    public void Dispose() => http.Dispose();

    private async Task<T> SendAsync<T>(HttpMethod method, string path, HttpContent? content, CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(method, path) { Content = content };
        using var response = await http.SendAsync(request, cancellationToken);
        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode) { throw Refused(response, body); }
        try
        {
            return JsonSerializer.Deserialize<T>(body, JsonOptions) ?? throw NotMastodon();
        }
        catch (JsonException e)
        {
            throw NotMastodon(e);
        }
    }

    private HttpRequestException NotMastodon(Exception? cause = null)
        => new($"{host} didn't answer as a Mastodon server does. Check the Server setting: it should be the address where you sign in.", cause);

    private HttpRequestException Refused(HttpResponseMessage response, string body)
    {
        var status = response.StatusCode;
        var reason = ReadError(body) ?? response.ReasonPhrase;
        return new HttpRequestException(status switch
        {
            HttpStatusCode.Unauthorized => $"{host} refused the access token: {reason}. Copy it again from Preferences > Development on your server.",
            HttpStatusCode.Forbidden => $"Mastodon refused: 403 {reason}. The application needs these permissions: profile, write:media, write:statuses. After changing them, copy the new access token.",
            _ => $"Mastodon refused: {(int)status} {reason}"
        }, null, status);
    }

    /// <summary>What Mastodon says is wrong, or null if something else answered, such as a proxy.</summary>
    private static string? ReadError(string body)
    {
        try
        {
            return JsonSerializer.Deserialize<MastodonError>(body, JsonOptions)?.Error;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
