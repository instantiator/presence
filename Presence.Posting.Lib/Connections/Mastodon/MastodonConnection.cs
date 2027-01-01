using System.Net;
using Presence.Posting.Lib.Constants;
using Presence.Posting.Lib.Helpers;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Connections.Mastodon;

/// <summary>Posts to an account on a Mastodon server.</summary>
public class MastodonConnection : AbstractNetworkConnection
{
    /// <summary>How many times to ask whether an image is ready, about once a second.</summary>
    private const int MaxImageChecks = 60;

    private readonly HttpMessageHandler? handler;
    private MastodonClient? client;
    private bool accountChecked;

    /// <summary>Creates a connection. It doesn't connect until you ask it to.</summary>
    public MastodonConnection(MastodonAccount account) : this(account, null)
    {
    }

    /// <param name="account">The account to connect to.</param>
    /// <param name="handler">Replaces the network, for testing.</param>
    internal MastodonConnection(MastodonAccount account, HttpMessageHandler? handler) : base(account)
    {
        this.handler = handler;
    }

    /// <inheritdoc/>
    public override bool Connected => accountChecked;

    /// <summary>Mastodon allows 300 requests in 5 minutes.</summary>
    protected override TimeSpan MinInterval => TimeSpan.FromSeconds(1);

    /// <inheritdoc/>
    protected override async Task<bool> ConnectImplementationAsync(INetworkAccount account, CancellationToken cancellationToken)
    {
        await DisconnectImplementationAsync();
        var server = RequireCredential(NetworkCredentialType.Server).ToServerUri(example: "mastodon.social");
        client = new MastodonClient(server, RequireCredential(NetworkCredentialType.AccessToken), Time, handler);

        await client.CheckAccountAsync(cancellationToken);
        accountChecked = true;
        return Connected;
    }

    /// <inheritdoc/>
    protected override async Task DisconnectImplementationAsync()
    {
        accountChecked = false;
        client?.Dispose();
        client = null;
    }

    /// <summary>
    /// What Mastodon's API calls the account's <see cref="NetworkCredentialType.Visibility"/>, or null to use the preference on its server.
    ///
    /// Our names are those that Mastodon shows people. Its API says "private", but every follower can see those posts.
    /// </summary>
    private string? Visibility => Setting(NetworkCredentialType.Visibility) switch
    {
        null => null,
        "public" => "public",
        "quiet-public" => "unlisted",
        "followers" => "private",
        _ => throw new ArgumentException($"Invalid setting: {NetworkCredentialType.Visibility}")
    };

    private MastodonClient RequireClient()
        => Connected && client != null ? client : throw NotConnected();

    /// <inheritdoc/>
    public override async Task<INetworkPostReference> PostAsync(CommonPost post, INetworkPostReference? replyTo = null, CancellationToken cancellationToken = default)
    {
        var connected = RequireClient();
        var warnings = new List<NetworkPostNotification>();
        var uploaded = await UploadImagesAsync(connected, post, warnings, cancellationToken);

        var mastodonPost = new MastodonPost(
            post.ComposeText(),
            (replyTo as MastodonPostReference)?.Id,
            uploaded.Count > 0 ? [.. uploaded.Select(upload => upload.MediaId)] : null,
            Visibility);
        MastodonStatus posted;
        try
        {
            await RateLimitAsync(cancellationToken);
            posted = await connected.PostAsync(mastodonPost, cancellationToken);
        }
        // With an inner exception, this was refused after an earlier try that may have been posted
        catch (HttpRequestException e) when (e is { StatusCode: HttpStatusCode.UnprocessableEntity, InnerException: null } && uploaded.Count > 0 && MaySkipImages(post))
        {
            // The server posts nothing when it refuses, so this doesn't post it twice. It doesn't reliably say which image was the problem
            foreach (var (image, _) in uploaded)
            {
                image.Uploaded = false;
                SkipImage(post, image, $"The server refused this post's images. {e.Message}", warnings);
            }
            await RateLimitAsync(cancellationToken);
            posted = await connected.PostAsync(mastodonPost with { MediaIds = null }, cancellationToken);
        }
        return new MastodonPostReference(posted.Id, posted.Url, post, [.. warnings, .. MastodonHashtags.FindProblems(post)]);
    }

    /// <summary>Uploads a post's images.</summary>
    /// <param name="connected">The client to upload them with.</param>
    /// <param name="post">The post.</param>
    /// <param name="warnings">Gains a warning for each image that's left out, if the account's settings allow that.</param>
    /// <param name="cancellationToken">Stops reading and uploading.</param>
    private async Task<List<(CommonPostImage Image, string MediaId)>> UploadImagesAsync(MastodonClient connected, CommonPost post, List<NetworkPostNotification> warnings, CancellationToken cancellationToken)
    {
        var uploaded = new List<(CommonPostImage Image, string MediaId)>();
        foreach (var image in post.Images)
        {
            var (data, mimeType) = await image.ReadAsync(cancellationToken);
            try
            {
                uploaded.Add((image, await UploadImageAsync(connected, image, data, mimeType, cancellationToken)));
            }
            // Mastodon answers 500 if it can't make a thumbnail of the image
            catch (HttpRequestException e) when (MaySkipImages(post)
                && e.StatusCode is HttpStatusCode.RequestEntityTooLarge or HttpStatusCode.UnprocessableEntity or HttpStatusCode.InternalServerError)
            {
                SkipImage(post, image, $"The server refused it. {e.Message}", warnings);
            }
        }
        return uploaded;
    }

    /// <summary>Uploads an image, and waits until it can be posted.</summary>
    /// <returns>Mastodon's id for the image.</returns>
    private async Task<string> UploadImageAsync(MastodonClient connected, CommonPostImage image, byte[] data, string mimeType, CancellationToken cancellationToken)
    {
        await RateLimitAsync(cancellationToken);
        var media = await connected.UploadAsync(data, mimeType, image.AltText, cancellationToken);

        for (var check = 0; media.Url == null; check++)
        {
            if (check == MaxImageChecks) { throw new HttpRequestException($"Mastodon is still processing an image after a minute: {image.SourceUrl}. Try again later."); }
            await RateLimitAsync(cancellationToken);
            media = await connected.GetMediaAsync(media.Id, cancellationToken);
        }

        image.Uploaded = true;
        return media.Id;
    }

    /// <inheritdoc/>
    public override async Task<bool> DeletePostAsync(INetworkPostReference reference, CancellationToken cancellationToken = default)
    {
        var connected = RequireClient();
        if (reference is not MastodonPostReference post)
        {
            throw new ArgumentException($"Not a Mastodon post reference: {reference.Network}", nameof(reference));
        }
        await RateLimitAsync(cancellationToken);
        await connected.DeleteAsync(post.Id, cancellationToken);
        return true;
    }
}
