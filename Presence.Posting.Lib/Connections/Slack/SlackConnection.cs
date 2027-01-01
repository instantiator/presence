using System.Net;
using System.Security.Authentication;
using System.Text.RegularExpressions;
using Presence.Posting.Lib.Constants;
using Presence.Posting.Lib.Helpers;
using Presence.SocialFormat.Lib.Networks.Slack;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Connections.Slack;

/// <summary>Posts to a Slack channel through a Slack app.</summary>
public partial class SlackConnection : AbstractNetworkConnection
{
    /// <summary>How many times to send a message in all, about once a second, while Slack processes its images.</summary>
    private const int MaxAttempts = 10;

    /// <summary>The longest description that Slack accepts for an image. It refuses the message if one is longer.</summary>
    private const int MaxAltTextLength = 2000;

    private readonly HttpMessageHandler? handler;
    private SlackClient? client;
    private bool tokenChecked;

    /// <summary>Creates a connection. It doesn't connect until you ask it to.</summary>
    public SlackConnection(SlackAccount account) : this(account, null)
    {
    }

    /// <param name="account">The account to connect to.</param>
    /// <param name="handler">Replaces the network, for testing.</param>
    internal SlackConnection(SlackAccount account, HttpMessageHandler? handler) : base(account)
    {
        this.handler = handler;
    }

    /// <inheritdoc/>
    public override bool Connected => tokenChecked;

    /// <summary>Slack allows about 1 message a second in each channel.</summary>
    protected override TimeSpan MinInterval => TimeSpan.FromSeconds(1);

    [GeneratedRegex(@"^xoxb-[A-Za-z0-9-]+\z")]
    private static partial Regex BotToken();

    /// <inheritdoc/>
    protected override async Task<bool> ConnectImplementationAsync(INetworkAccount account, CancellationToken cancellationToken)
    {
        await DisconnectImplementationAsync();
        var token = RequireCredential(NetworkCredentialType.BotToken);
        if (!BotToken().IsMatch(token))
        {
            throw new ArgumentException($"Invalid credential: {NetworkCredentialType.BotToken}. It should be the Bot User OAuth Token from your Slack app, which starts with xoxb-");
        }

        client = new SlackClient(token, handler);
        try
        {
            await client.CheckTokenAsync(cancellationToken);
        }
        catch (SlackException e) when (e.RefusedToken)
        {
            throw new AuthenticationException(e.Message, e);
        }
        tokenChecked = true;
        return Connected;
    }

    /// <inheritdoc/>
    protected override async Task DisconnectImplementationAsync()
    {
        tokenChecked = false;
        client?.Dispose();
        client = null;
    }

    private SlackClient RequireClient()
        => Connected && client != null ? client : throw NotConnected();

    /// <inheritdoc/>
    public override async Task<INetworkPostReference> PostAsync(CommonPost post, INetworkPostReference? replyTo = null, CancellationToken cancellationToken = default)
    {
        var connected = RequireClient();
        var text = SlackMrkdwn.Compose(post);
        var parent = replyTo as SlackPostReference;
        var warnings = new List<NetworkPostNotification>();
        var uploaded = await UploadImagesAsync(connected, post, warnings, cancellationToken);

        var message = new SlackMessage
        {
            Channel = RequireCredential(NetworkCredentialType.Channel),
            // Slack only accepts the first message of a thread here, not another reply
            ThreadTs = parent?.ThreadTs ?? parent?.Ts,
            Text = text,
            Blocks = uploaded.Count == 0 ? null : [
                .. SlackSectionBlock.Divide(text),
                .. uploaded.Select(upload => new SlackImageBlock(upload.Image.AltText) { File = upload.File })]
        };

        SlackPosted posted;
        try
        {
            posted = await SendAsync(connected, message, cancellationToken);
        }
        catch (SlackException e) when (e.RefusedPostForImages && uploaded.Count > 0 && MaySkipImages(post))
        {
            // Slack posts nothing when it refuses, so this doesn't post it twice. It doesn't say which image was the problem
            await DeleteImagesAsync(connected, uploaded.Select(upload => upload.File.Id));
            uploaded.ForEach(upload => SkipImage(post, upload.Image, e.Message, warnings));
            uploaded.Clear();
            posted = await SendAsync(connected, message with { Blocks = null }, cancellationToken);
        }
        catch (HttpRequestException e) when (e is SlackException { MayHaveWorked: false } || e.StatusCode == HttpStatusCode.TooManyRequests)
        {
            // nothing shows the images now. If one can't be deleted, why the post failed still matters more
            await DeleteImagesAsync(connected, uploaded.Select(upload => upload.File.Id));
            throw;
        }
        foreach (var (image, _) in uploaded) { image.Uploaded = true; }

        var link = await FindLinkAsync(connected, posted, cancellationToken);
        var fileIds = uploaded.Count == 0 ? null : string.Join(',', uploaded.Select(upload => upload.File.Id));
        return new SlackPostReference(posted.Channel, posted.Ts, message.ThreadTs, post, warnings, link, fileIds);
    }

    /// <summary>
    /// Finds the address of a message that was just sent.
    ///
    /// NB. This never fails, even if it's cancelled, as the message would then look as if it wasn't sent.
    /// It doesn't wait its turn, as Slack allows hundreds of these a minute.
    /// </summary>
    private static async Task<string?> FindLinkAsync(SlackClient connected, SlackPosted posted, CancellationToken cancellationToken)
    {
        try
        {
            return await connected.GetPermalinkAsync(posted.Channel, posted.Ts, cancellationToken);
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>Uploads a post's images, once it has checked that they can all be used.</summary>
    /// <param name="connected">The client.</param>
    /// <param name="post">The post.</param>
    /// <param name="warnings">Gains a warning for each image that's left out, if the account's settings allow that.</param>
    /// <param name="cancellationToken">Stops reading and uploading.</param>
    private async Task<List<(CommonPostImage Image, SlackFile File)>> UploadImagesAsync(SlackClient connected, CommonPost post, List<NetworkPostNotification> warnings, CancellationToken cancellationToken)
    {
        var images = new List<CommonPostImage>();
        var contents = new List<(byte[] Data, string MimeType)>();
        foreach (var image in post.Images)
        {
            var content = await image.ReadAsync(cancellationToken);
            if (FindProblem(image, content.MimeType) is { } problem)
            {
                if (!MaySkipImages(post)) { throw new ArgumentException($"{problem}: {image.SourceUrl}"); }
                SkipImage(post, image, $"{problem}.", warnings);
                continue;
            }
            images.Add(image);
            contents.Add(content);
        }

        if (images.Count == 0) { return []; }
        return MaySkipImages(post)
            ? await UploadSeparatelyAsync(connected, post, images, contents, warnings, cancellationToken)
            : [.. images.Zip(await connected.UploadImagesAsync(contents, cancellationToken))];
    }

    /// <summary>Uploads images one at a time, so that if Slack refuses one, only that is left out.</summary>
    private async Task<List<(CommonPostImage Image, SlackFile File)>> UploadSeparatelyAsync(SlackClient connected, CommonPost post, List<CommonPostImage> images, List<(byte[] Data, string MimeType)> contents, List<NetworkPostNotification> warnings, CancellationToken cancellationToken)
    {
        var uploaded = new List<(CommonPostImage Image, SlackFile File)>();
        try
        {
            foreach (var (image, content) in images.Zip(contents))
            {
                try
                {
                    uploaded.Add((image, (await connected.UploadImagesAsync([content], cancellationToken))[0]));
                }
                catch (HttpRequestException e) when (SlackClient.RefusedImage(e))
                {
                    SkipImage(post, image, e.Message, warnings);
                }
            }
            return uploaded;
        }
        catch (Exception)
        {
            // the post won't be sent, so nothing will show the images before this one
            await DeleteImagesAsync(connected, uploaded.Select(upload => upload.File.Id));
            throw;
        }
    }

    /// <summary>Says why Slack would refuse an image, or returns null if it should accept it.</summary>
    private static string? FindProblem(CommonPostImage image, string mimeType)
    {
        if (image.AltText.Length > MaxAltTextLength)
        {
            return $"Slack accepts up to {MaxAltTextLength} characters of alt text for an image, and this has {image.AltText.Length}";
        }
        return mimeType is "image/png" or "image/jpeg" or "image/gif" ? null : "Slack can only show PNG, JPEG and GIF images";
    }

    /// <summary>
    /// Sends a message. If Slack refuses its images, this tries again, as it may still be processing them.
    ///
    /// NB. This can't post anything twice, as Slack posts nothing when it refuses.
    /// </summary>
    private async Task<SlackPosted> SendAsync(SlackClient connected, SlackMessage message, CancellationToken cancellationToken)
    {
        for (var attempt = 1; ; attempt++)
        {
            await RateLimitAsync(cancellationToken);
            try
            {
                return await connected.PostMessageAsync(message);
            }
            catch (SlackException e) when (e.Code == "invalid_blocks" && message.Blocks != null && attempt < MaxAttempts)
            {
                // the next attempt waits for its turn
            }
        }
    }

    /// <summary>
    /// Deletes a message, and then its images from Slack's storage.
    ///
    /// NB. Cancelling has no effect once the message is being deleted, so that its images aren't left behind.
    ///
    /// NB. If Slack can't find the message, its images are still deleted, as an earlier try may have left them.
    /// So if you made the reference yourself, check that its values belong together.
    /// </summary>
    /// <returns>Whether it was all deleted.</returns>
    /// <exception cref="HttpRequestException">
    /// Slack couldn't be reached, or refused. If only the images are left, the error says so. Call this again to try them again.
    /// </exception>
    public override async Task<bool> DeletePostAsync(INetworkPostReference reference, CancellationToken cancellationToken = default)
    {
        var connected = RequireClient();
        if (reference is not SlackPostReference post)
        {
            throw new ArgumentException($"Not a post from a Slack app: {reference.Network}", nameof(reference));
        }
        await RateLimitAsync(cancellationToken);
        try
        {
            await connected.DeleteMessageAsync(post.Channel, post.Ts);
        }
        catch (SlackException e) when (e.Code == "message_not_found" && post.FileIds.Length > 0)
        {
            // an earlier try may have deleted the message, but not its images
        }

        var problem = await DeleteImagesAsync(connected, post.FileIds);
        return problem == null
            ? true
            : throw new HttpRequestException($"The message was deleted, but some of its images may still be in Slack's storage. Delete the post again to try them again. {problem.Message}", problem);
    }

    /// <summary>Tries to delete every image, even if one can't be. An image that's already gone counts as deleted.</summary>
    /// <returns>The first problem, or null if none are left.</returns>
    private async Task<Exception?> DeleteImagesAsync(SlackClient connected, IEnumerable<string> fileIds)
    {
        Exception? problem = null;
        foreach (var id in fileIds)
        {
            await RateLimitAsync(CancellationToken.None);
            try
            {
                await connected.DeleteFileAsync(id);
            }
            catch (SlackException e) when (e.Code is "file_deleted" or "file_not_found")
            {
                // there's nothing left to delete
            }
            catch (Exception e) when (e is HttpRequestException or OperationCanceledException)
            {
                problem ??= e;
            }
        }
        return problem;
    }
}
