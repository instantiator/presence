using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace Presence.Posting.Lib.Connections.Slack;

/// <summary>
/// A minimal client for Slack's Web API, covering only the calls Presence needs.
/// See: https://docs.slack.dev/reference/methods
///
/// NB. The token mustn't appear in errors.
/// </summary>
internal sealed class SlackClient : IDisposable
{
    private static readonly JsonSerializerOptions JsonOptions = new() { PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower };

    private readonly string token;
    private readonly HttpClient http;

    /// <param name="token">The Slack app's bot token.</param>
    /// <param name="handler">Replaces the network, for testing.</param>
    public SlackClient(string token, HttpMessageHandler? handler = null)
    {
        this.token = token;
        http = new HttpClient(handler ?? new HttpClientHandler()) { BaseAddress = new Uri("https://slack.com/api/") };
    }

    /// <summary>Checks that Slack accepts the token.</summary>
    public Task CheckTokenAsync(CancellationToken cancellationToken)
        => CallAsync<SlackResult>("auth.test", null, cancellationToken);

    /// <summary>
    /// Sends a message. This can't be cancelled, as it would be unclear whether the message had arrived.
    /// </summary>
    public Task<SlackPosted> PostMessageAsync(SlackMessage message)
        => CallAsync<SlackPosted>("chat.postMessage", JsonContent.Create(message), CancellationToken.None);

    /// <summary>Deletes a message. This can't be cancelled, as it would be unclear whether the message had gone.</summary>
    /// <param name="channel">The channel's ID.</param>
    /// <param name="ts">What Slack calls the message.</param>
    public Task DeleteMessageAsync(string channel, string ts)
        => CallAsync<SlackResult>("chat.delete", CreateForm(("channel", channel), ("ts", ts)), CancellationToken.None);

    /// <summary>Finds the web address of a message. This needs no permission.</summary>
    /// <param name="channel">The channel's ID.</param>
    /// <param name="ts">What Slack calls the message.</param>
    /// <param name="cancellationToken">Stops waiting for Slack.</param>
    public async Task<string?> GetPermalinkAsync(string channel, string ts, CancellationToken cancellationToken)
        => (await CallAsync<SlackPermalink>("chat.getPermalink", CreateForm(("channel", channel), ("message_ts", ts)), cancellationToken)).Permalink;

    /// <summary>Deletes a file from Slack's storage. This can't be cancelled, so that a post's images aren't left behind.</summary>
    public Task DeleteFileAsync(string id)
        => CallAsync<SlackResult>("files.delete", CreateForm(("file", id)), CancellationToken.None);

    /// <summary>
    /// Uploads images, which only the app can see until they're shown in a message.
    ///
    /// NB. Slack takes a second or two to process them. Until then, it refuses a message that shows one, with <c>invalid_blocks</c>.
    /// </summary>
    /// <returns>Slack's ID for each image, in order.</returns>
    public async Task<IReadOnlyList<SlackFile>> UploadImagesAsync(IReadOnlyList<(byte[] Data, string MimeType)> images, CancellationToken cancellationToken)
    {
        var files = new List<SlackFile>();
        foreach (var (data, mimeType) in images)
        {
            // the image's own name isn't sent, as it could be private
            var upload = await CallAsync<SlackUpload>("files.getUploadURLExternal",
                CreateForm(("filename", $"image.{mimeType.Split('/')[^1]}"), ("length", $"{data.Length}")), cancellationToken);
            await SendFileAsync(upload.UploadUrl, data, cancellationToken);
            files.Add(new SlackFile(upload.FileId));
        }
        await CallAsync<SlackResult>("files.completeUploadExternal", CreateForm(("files", JsonSerializer.Serialize(files))), cancellationToken);
        return files;
    }

    /// <summary>Whether <see cref="UploadImagesAsync"/> failed because Slack refused the image, rather than for another reason such as a lost connection.</summary>
    public static bool RefusedImage(HttpRequestException problem) => problem is SlackException { RefusedImage: true }
        || problem.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.RequestEntityTooLarge or HttpStatusCode.UnsupportedMediaType;

    public void Dispose() => http.Dispose();

    private static FormUrlEncodedContent CreateForm(params (string Name, string Value)[] values)
        => new(values.Select(value => KeyValuePair.Create(value.Name, value.Value)));

    /// <summary>Sends a file to the address that Slack gave for it, which doesn't need the token.</summary>
    private async Task SendFileAsync(Uri address, byte[] data, CancellationToken cancellationToken)
    {
        using var content = new ByteArrayContent(data);
        using var response = await http.PostAsync(address, content, cancellationToken);
        if (!response.IsSuccessStatusCode) { throw Refused(response, "an image"); }
    }

    /// <exception cref="SlackException">Slack refused, and said why.</exception>
    /// <exception cref="HttpRequestException">Slack couldn't be reached, or wasn't working.</exception>
    private async Task<T> CallAsync<T>(string method, HttpContent? content, CancellationToken cancellationToken) where T : SlackResult
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, method) { Content = content };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        using var response = await http.SendAsync(request, cancellationToken);
        if (!response.IsSuccessStatusCode) { throw Refused(response, method); }

        var body = await response.Content.ReadAsStringAsync(cancellationToken);
        try
        {
            // most refusals still have a successful status
            var result = JsonSerializer.Deserialize<T>(body, JsonOptions);
            return result is { Ok: true } ? result : throw new SlackException(result?.Error ?? "unknown_error");
        }
        catch (JsonException e)
        {
            throw new HttpRequestException($"Slack's answer to {method} wasn't in the form we expect.", e);
        }
    }

    private static HttpRequestException Refused(HttpResponseMessage response, string what)
        => new($"Slack refused {what}: {(int)response.StatusCode} {response.ReasonPhrase}", null, response.StatusCode);
}
