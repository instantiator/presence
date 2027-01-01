using System.Net;
using System.Text;
using System.Text.Json;

namespace Presence.Posting.Lib.Tests;

/// <summary>A request that a <see cref="FakeServer"/> received.</summary>
internal sealed record SentRequest(string Method, string Url, string? Authorization, string? ContentType, byte[] Body)
{
    /// <summary>What the network should recognise a repeated request by, if it was given.</summary>
    public string? IdempotencyKey { get; init; }

    public JsonElement Json => JsonSerializer.Deserialize<JsonElement>(Body);
}

/// <summary>
/// Stands in for the network: records each request, and answers using <paramref name="respond"/>.
/// </summary>
internal sealed class FakeServer(Func<SentRequest, (HttpStatusCode, string)> respond) : HttpMessageHandler
{
    public List<SentRequest> Requests { get; } = [];

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var sent = new SentRequest(
            request.Method.Method,
            request.RequestUri?.ToString() ?? string.Empty,
            request.Headers.Authorization?.ToString(),
            request.Content?.Headers.ContentType?.MediaType,
            request.Content == null ? [] : await request.Content.ReadAsByteArrayAsync(cancellationToken))
        {
            IdempotencyKey = request.Headers.TryGetValues("Idempotency-Key", out var keys) ? keys.Single() : null
        };
        (HttpStatusCode status, string body) answer;
        lock (Requests)
        {
            Requests.Add(sent);
            answer = respond(sent);
        }
        // as on a real network, cancelling loses the answer, even though the request arrived
        cancellationToken.ThrowIfCancellationRequested();
        return new HttpResponseMessage(answer.status) { Content = new StringContent(answer.body, Encoding.UTF8, "application/json") };
    }
}
