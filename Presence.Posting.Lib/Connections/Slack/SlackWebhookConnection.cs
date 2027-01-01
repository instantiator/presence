using System.Net;
using System.Net.Mime;
using System.Text;
using System.Text.Json;
using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Helpers;
using Presence.SocialFormat.Lib.Networks.Slack;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Connections.Slack;

/// <summary>
/// Posts to a Slack channel through an incoming webhook.
///
/// NB. Anyone with the webhook's address can post to it, so it mustn't appear in errors.
/// </summary>
public class SlackWebhookConnection : AbstractNetworkConnection
{
    private Uri? webhook;
    private HttpClient? client;

    /// <summary>Creates a connection. It doesn't connect until you ask it to.</summary>
    public SlackWebhookConnection(SlackWebhookAccount account) : base(account)
    {
    }

    /// <inheritdoc/>
    public override bool Connected => client != null;

    /// <inheritdoc/>
    protected override TimeSpan MinInterval => TimeSpan.FromSeconds(1);

    /// <inheritdoc/>
    protected override async Task<bool> ConnectImplementationAsync(INetworkAccount account, CancellationToken cancellationToken)
    {
        webhook = RequireCredential(NetworkCredentialType.IncomingWebhookUrl).ToUri();
        if (webhook?.UriIsHttp() != true) { throw new ArgumentException($"Invalid credential: {NetworkCredentialType.IncomingWebhookUrl}. It should be a web address."); }

        client?.Dispose();
        client = new HttpClient();
        return Connected;
    }

    /// <inheritdoc/>
    protected override async Task DisconnectImplementationAsync()
    {
        client?.Dispose();
        client = null;
    }

    /// <inheritdoc/>
    public override async Task<INetworkPostReference> PostAsync(CommonPost post, INetworkPostReference? replyTo = null, CancellationToken cancellationToken = default)
    {
        if (client == null || webhook == null) { throw NotConnected(); }

        // a webhook can't upload files, but SlackConnection can
        var images = post.Images.ToLookup(image => image.SourceUrl.ToUri()?.UriIsHttp() == true);
        var imagesToSend = images[true].ToList();
        var warnings = images[false].Select(ImageNotOnTheWeb).ToList();

        var text = SlackMrkdwn.Compose(post);
        if (warnings.Count > 0 && imagesToSend.Count == 0 && string.IsNullOrWhiteSpace(text))
        {
            throw new InvalidOperationException($"There was nothing to post. {string.Join(" ", warnings.Select(warning => warning.Message))}");
        }

        await RateLimitAsync(cancellationToken);
        try
        {
            await SendAsync(client, webhook, text, imagesToSend);
        }
        catch (HttpRequestException e) when (e.StatusCode == HttpStatusCode.BadRequest && imagesToSend.Count > 0 && MaySkipImages(post))
        {
            // Slack posts nothing when it refuses, so this doesn't post it twice. It doesn't say which image was the problem
            warnings.AddRange(imagesToSend.Select(image => ImageRefused(image, "Slack refused this post's images. Each must be a public PNG, JPEG or GIF.")));
            imagesToSend.Clear();
            await RateLimitAsync(cancellationToken);
            await SendAsync(client, webhook, text, imagesToSend);
        }
        imagesToSend.ForEach(image => image.Uploaded = true);

        // Incoming webhooks don't return the post's ts, so the reference can't identify it
        return new SlackWebhookPostReference(null, post, warnings);
    }

    /// <summary>NB. Once this starts it can't be cancelled, as we wouldn't know whether the post was sent.</summary>
    private static async Task SendAsync(HttpClient client, Uri webhook, string text, List<CommonPostImage> images)
    {
        var post = new SlackMessage
        {
            Text = text,
            Blocks = images.Count == 0 ? null : [
                .. SlackSectionBlock.Divide(text),
                .. images.Select(image => new SlackImageBlock(image.AltText) { ImageUrl = image.SourceUrl.ToUri()?.AbsoluteUri })]
        };
        using var content = new StringContent(JsonSerializer.Serialize(post), Encoding.UTF8, MediaTypeNames.Application.Json);
        using var response = await client.PostAsync(webhook, content, CancellationToken.None);
        if (response.IsSuccessStatusCode) { return; }

        // An error page can quote the address that was asked for
        var reason = (await response.Content.ReadAsStringAsync(CancellationToken.None)).Replace(webhook.AbsolutePath, "(webhook)");
        // Slack doesn't say which image it couldn't show
        var problem = response.StatusCode == HttpStatusCode.BadRequest && images.Count > 0
            ? $"Slack refused this post, probably because of its images: {string.Join(", ", images.Select(image => image.SourceUrl))}. Each must be a public PNG, JPEG or GIF. Slack said:"
            : "Posting to Slack failed:";
        throw new HttpRequestException($"{problem} {response.StatusCode} {reason}".TrimEnd(), null, response.StatusCode);
    }

    private static NetworkPostNotification ImageNotOnTheWeb(CommonPostImage image) => new()
    {
        Message = $"Image not posted: {image.SourceUrl ?? image.AltText}. A Slack webhook can only show images that are on the web (https://...). To post this one, use the Slack network.",
        NotificationType = NetworkPostNotificationType.ImageUpload,
        Severity = NetworkPostNotificationSeverity.Warning
    };

    /// <summary>Not possible, as Slack doesn't let a webhook delete posts.</summary>
    /// <exception cref="NotSupportedException">Always.</exception>
    public override Task<bool> DeletePostAsync(INetworkPostReference reference, CancellationToken cancellationToken = default)
        => throw new NotSupportedException("Incoming webhooks do not support post deletion");
}
