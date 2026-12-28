using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Authentication;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Presence.Posting.Lib.Connections.AT;

/// <summary>
/// A minimal AT Protocol client, covering only the calls Presence needs.
/// See: https://docs.bsky.app/docs/category/http-reference
/// </summary>
internal sealed class AtProtoClient : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly HttpClient http;
    private readonly SemaphoreSlim refreshLock = new(1, 1);

    /// <param name="server">The server that hosts the account.</param>
    /// <param name="handler">Replaces the network, for testing.</param>
    public AtProtoClient(Uri server, HttpMessageHandler? handler = null)
    {
        http = new HttpClient(handler ?? new HttpClientHandler()) { BaseAddress = server };
    }

    public AtSession? Session { get; private set; }

    /// <exception cref="AuthenticationException">The server refused to sign in.</exception>
    public async Task<AtSession> SignInAsync(string identifier, string password)
    {
        using var request = CreateRequest("com.atproto.server.createSession", JsonContent.Create(new { identifier, password }));
        return await StartSessionAsync(request);
    }

    /// <summary>Uploads an image, and returns the server's description of it.</summary>
    public async Task<JsonElement> UploadBlobAsync(byte[] data, string mimeType)
    {
        var result = await CallAsync<BlobResult>("com.atproto.repo.uploadBlob", () =>
        {
            var content = new ByteArrayContent(data);
            content.Headers.ContentType = new MediaTypeHeaderValue(mimeType);
            return content;
        });
        return result.Blob;
    }

    public Task<AtRecordRef> CreatePostAsync(AtPost post)
        => CallAsync<AtRecordRef>("com.atproto.repo.createRecord", () => JsonContent.Create(
            new { repo = RequireSession().Did, collection = AtPost.Collection, validate = true, record = post },
            options: JsonOptions));

    public Task DeletePostAsync(string recordKey)
        => CallAsync<JsonElement>("com.atproto.repo.deleteRecord", () => JsonContent.Create(
            new { repo = RequireSession().Did, collection = AtPost.Collection, rkey = recordKey },
            options: JsonOptions));

    public void Dispose()
    {
        http.Dispose();
        refreshLock.Dispose();
    }

    private AtSession RequireSession()
        => Session ?? throw new InvalidOperationException("Not signed in");

    /// <summary>
    /// Makes an authenticated call, renewing an expired session once.
    /// </summary>
    /// <param name="method">The method's NSID.</param>
    /// <param name="createContent">Creates the body. Content can only be sent once, so a retry needs a new one.</param>
    private async Task<T> CallAsync<T>(string method, Func<HttpContent> createContent)
    {
        var token = RequireSession().AccessJwt;
        var (result, error) = await SendAuthenticatedAsync<T>(method, createContent, token);
        if (error?.Name == "ExpiredToken")
        {
            token = await RefreshAsync(token);
            (result, error) = await SendAuthenticatedAsync<T>(method, createContent, token);
        }
        return error == null
            ? result ?? throw new HttpRequestException($"{method}: empty response")
            : throw new HttpRequestException($"{method}: {error}", null, error.Status);
    }

    private async Task<(T?, ApiError?)> SendAuthenticatedAsync<T>(string method, Func<HttpContent> createContent, string token)
    {
        using var request = CreateRequest(method, createContent(), token);
        return await SendAsync<T>(request);
    }

    /// <summary>
    /// Renews the session, unless a concurrent call has already replaced the expired token.
    /// </summary>
    private async Task<string> RefreshAsync(string expiredToken)
    {
        await refreshLock.WaitAsync();
        try
        {
            var session = RequireSession();
            if (session.AccessJwt != expiredToken) { return session.AccessJwt; }
            using var request = CreateRequest("com.atproto.server.refreshSession", null, session.RefreshJwt);
            return (await StartSessionAsync(request)).AccessJwt;
        }
        finally
        {
            refreshLock.Release();
        }
    }

    private async Task<AtSession> StartSessionAsync(HttpRequestMessage request)
    {
        var (session, error) = await SendAsync<AtSession>(request);
        if (error != null) { throw new AuthenticationException(error.ToString()); }
        Session = session ?? throw new AuthenticationException("Authentication returned no session");
        return Session;
    }

    private static HttpRequestMessage CreateRequest(string method, HttpContent? content, string? token = null)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"xrpc/{method}") { Content = content };
        if (token != null) { request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token); }
        return request;
    }

    private async Task<(T?, ApiError?)> SendAsync<T>(HttpRequestMessage request)
    {
        using var response = await http.SendAsync(request);
        return response.IsSuccessStatusCode
            ? (await response.Content.ReadFromJsonAsync<T>(JsonOptions), null)
            : (default, await ReadErrorAsync(response));
    }

    private static async Task<ApiError> ReadErrorAsync(HttpResponseMessage response)
    {
        var body = await response.Content.ReadAsStringAsync();
        try
        {
            var error = JsonSerializer.Deserialize<ErrorResult>(body, JsonOptions);
            return new ApiError(response.StatusCode, error?.Error, error?.Message);
        }
        catch (JsonException)
        {
            // Proxies and gateways report their errors as HTML or text, so only the status is useful
            return new ApiError(response.StatusCode, null, response.ReasonPhrase);
        }
    }

    private sealed record BlobResult(JsonElement Blob);

    private sealed record ErrorResult(string? Error, string? Message);

    /// <summary>Why the server rejected a call.</summary>
    private sealed record ApiError(HttpStatusCode Status, string? Name, string? Message)
    {
        public override string ToString() => $"{(int)Status} {Name ?? Status.ToString()}: {Message}";
    }
}
