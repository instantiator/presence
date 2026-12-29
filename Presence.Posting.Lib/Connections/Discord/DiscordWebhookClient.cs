using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Authentication;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Presence.Posting.Lib.Connections.Discord;

/// <summary>
/// A minimal client for one Discord webhook, covering only the calls Presence needs.
/// See: https://docs.discord.com/developers/resources/webhook
///
/// NB. Anyone with the webhook's address can post to it, so it mustn't appear in errors.
/// </summary>
internal sealed class DiscordWebhookClient : IDisposable
{
    /// <summary>How many times to send a request in all, if Discord says that there have been too many.</summary>
    private const int MaxAttempts = 3;

    /// <summary>The longest that Discord can ask us to wait, in seconds, before we give up instead.</summary>
    private const int MaxWait = 60;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly string address;
    private readonly TimeProvider time;
    private readonly HttpClient http;

    /// <param name="webhook">The webhook's address.</param>
    /// <param name="time">Measures any waiting.</param>
    /// <param name="handler">Replaces the network, for testing.</param>
    public DiscordWebhookClient(Uri webhook, TimeProvider time, HttpMessageHandler? handler = null)
    {
        address = webhook.AbsoluteUri.TrimEnd('/');
        this.time = time;
        http = new HttpClient(handler ?? new HttpClientHandler { AllowAutoRedirect = false });
        // Discord can block clients that don't name themselves in this form
        http.DefaultRequestHeaders.UserAgent.ParseAdd($"DiscordBot (https://github.com/instantiator/presence, {typeof(DiscordWebhookClient).Assembly.GetName().Version})");
    }

    /// <summary>Checks that the webhook exists.</summary>
    /// <exception cref="AuthenticationException">Discord doesn't recognise it.</exception>
    /// <exception cref="HttpRequestException">Discord couldn't be reached, or wasn't working.</exception>
    public async Task<DiscordWebhook> CheckAsync(CancellationToken cancellationToken)
    {
        try
        {
            return Read<DiscordWebhook>(await SendAsync(() => new HttpRequestMessage(HttpMethod.Get, address), cancellationToken, cancellationToken));
        }
        catch (HttpRequestException e) when (e.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.NotFound)
        {
            throw new AuthenticationException("Discord doesn't recognise this webhook. Copy its address again, or create a new one if it was deleted.", e);
        }
    }

    /// <summary>
    /// Sends a message, with any images attached.
    ///
    /// NB. Cancelling only stops the wait to try again. Once the message is being sent, it would be unclear whether it had arrived.
    /// </summary>
    public async Task<DiscordSentMessage> PostAsync(DiscordMessage message, IReadOnlyList<(byte[] Data, string MimeType)> images, CancellationToken cancellationToken)
    {
        // without wait=true, Discord doesn't say if it couldn't save the message
        return Read<DiscordSentMessage>(await SendAsync(
            () => new HttpRequestMessage(HttpMethod.Post, $"{address}?wait=true") { Content = CreateContent(message, images) },
            sending: CancellationToken.None,
            waiting: cancellationToken));
    }

    public Task DeleteAsync(string id, CancellationToken cancellationToken)
        => SendAsync(() => new HttpRequestMessage(HttpMethod.Delete, $"{address}/messages/{Uri.EscapeDataString(id)}"), cancellationToken, cancellationToken);

    public void Dispose() => http.Dispose();

    private static HttpContent CreateContent(DiscordMessage message, IReadOnlyList<(byte[] Data, string MimeType)> images)
    {
        var json = JsonContent.Create(message, options: JsonOptions);
        if (images.Count == 0) { return json; }

        var form = new MultipartFormDataContent { { json, "payload_json" } };
        for (var i = 0; i < images.Count; i++)
        {
            var (data, mimeType) = images[i];
            var file = new ByteArrayContent(data);
            file.Headers.ContentType = new MediaTypeHeaderValue(mimeType);
            // Discord only shows a file as an image if its name ends as an image's does, eg. image0.png
            form.Add(file, $"files[{i}]", $"image{i}.{mimeType.Split('/', '+')[1]}");
        }
        return form;
    }

    /// <summary>
    /// Sends a request. If there have been too many, waits for as long as Discord asks, and tries again.
    /// </summary>
    /// <param name="createRequest">Creates the request. One can only be sent once, so trying again needs another.</param>
    /// <param name="sending">Stops a request that is being sent.</param>
    /// <param name="waiting">Stops the wait between requests.</param>
    /// <returns>The body of the answer.</returns>
    /// <exception cref="HttpRequestException">Discord refused.</exception>
    private async Task<string> SendAsync(Func<HttpRequestMessage> createRequest, CancellationToken sending, CancellationToken waiting)
    {
        for (var attempt = 1; ; attempt++)
        {
            using var request = createRequest();
            using var response = await http.SendAsync(request, sending);
            var body = await response.Content.ReadAsStringAsync(sending);
            if (response.IsSuccessStatusCode) { return body; }

            var error = ReadError(body);
            if (response.StatusCode != HttpStatusCode.TooManyRequests || attempt == MaxAttempts || error?.RetryAfter is not (>= 0 and <= MaxWait))
            {
                throw Refused(response, error);
            }
            await Task.Delay(TimeSpan.FromSeconds(error.RetryAfter.Value), time, waiting);
        }
    }

    private HttpRequestException Refused(HttpResponseMessage response, DiscordError? error)
    {
        var reason = $"{error?.Message ?? response.ReasonPhrase} {error?.Errors}".TrimEnd();
        var token = address.Split('/')[^1];
        return new HttpRequestException($"Discord refused: {(int)response.StatusCode} {reason.Replace(token, "(webhook)")}", null, response.StatusCode);
    }

    /// <summary>What Discord says is wrong, or null if something else answered, such as a proxy.</summary>
    private static DiscordError? ReadError(string body)
    {
        try
        {
            return JsonSerializer.Deserialize<DiscordError>(body, JsonOptions);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static T Read<T>(string body)
    {
        const string problem = "The webhook's address didn't answer as Discord does. Copy it again from Discord.";
        try
        {
            return JsonSerializer.Deserialize<T>(body, JsonOptions) ?? throw new HttpRequestException(problem);
        }
        catch (JsonException e)
        {
            throw new HttpRequestException(problem, e);
        }
    }
}
