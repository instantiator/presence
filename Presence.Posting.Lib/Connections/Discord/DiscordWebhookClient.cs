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

    /// <summary>What Discord's error codes are kept as, in <see cref="Exception.Data"/>.</summary>
    private const string CodeKey = "code";

    /// <summary>Where <see cref="Exception.Data"/> says whether the images were the problem.</summary>
    private const string RefusedImagesKey = "refused images";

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
    /// <param name="message">The message.</param>
    /// <param name="images">The files that its attachments describe.</param>
    /// <param name="threadId">The forum post to send it to, or null for the webhook's own channel.</param>
    /// <param name="cancellationToken">Stops waiting.</param>
    public async Task<DiscordSentMessage> PostAsync(DiscordMessage message, IReadOnlyList<(byte[] Data, string MimeType)> images, string? threadId, CancellationToken cancellationToken)
    {
        // without wait=true, Discord doesn't say if it couldn't save the message
        var url = $"{address}?wait=true" + (threadId == null ? "" : $"&{ThreadParameter(threadId)}");
        return Read<DiscordSentMessage>(await SendAsync(
            () => new HttpRequestMessage(HttpMethod.Post, url) { Content = CreateContent(message, images) },
            sending: CancellationToken.None,
            waiting: cancellationToken));
    }

    /// <param name="id">The message.</param>
    /// <param name="threadId">The forum post that it's in, or null if it's in the webhook's own channel.</param>
    /// <param name="cancellationToken">Stops the request.</param>
    public Task DeleteAsync(string id, string? threadId, CancellationToken cancellationToken)
    {
        var url = $"{address}/messages/{Uri.EscapeDataString(id)}" + (threadId == null ? "" : $"?{ThreadParameter(threadId)}");
        return SendAsync(() => new HttpRequestMessage(HttpMethod.Delete, url), cancellationToken, cancellationToken);
    }

    /// <summary>Whether Discord refused a message because the webhook belongs to a forum, and it had no title.</summary>
    public static bool IsForum(HttpRequestException refusal) => refusal.Data[CodeKey] is 220001;

    /// <summary>Whether Discord refused a message because it had a title, and the webhook doesn't belong to a forum.</summary>
    public static bool IsNotForum(HttpRequestException refusal) => refusal.Data[CodeKey] is 220003;

    /// <summary>Whether Discord refused a message, and so didn't post it, because of its images.</summary>
    public static bool RefusedImages(HttpRequestException refusal) => refusal.Data[RefusedImagesKey] is true;

    public void Dispose() => http.Dispose();

    private static string ThreadParameter(string threadId) => $"thread_id={Uri.EscapeDataString(threadId)}";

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
        return new HttpRequestException($"Discord refused: {(int)response.StatusCode} {reason.Replace(token, "(webhook)")}", null, response.StatusCode)
        {
            Data = { [CodeKey] = error?.Code, [RefusedImagesKey] = IsAboutImages(response.StatusCode, error) }
        };
    }

    /// <summary>
    /// Whether the images were the problem: they're too big, too many or not valid, or the Discord server can't have files.
    /// See: https://docs.discord.com/developers/topics/opcodes-and-status-codes#json-json-error-codes
    /// </summary>
    private static bool IsAboutImages(HttpStatusCode status, DiscordError? error)
    {
        // after a server error, the message may have been posted
        if (status >= HttpStatusCode.InternalServerError) { return false; }

        return status == HttpStatusCode.RequestEntityTooLarge
            || error?.Code is 30015 or 40005 or 50045 or 50046 or 50110 or 50123 or 400001
            // names the part of the message that's wrong, eg. alt text that's too long
            || (error?.Errors is { ValueKind: JsonValueKind.Object } errors && errors.TryGetProperty("attachments", out _));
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
