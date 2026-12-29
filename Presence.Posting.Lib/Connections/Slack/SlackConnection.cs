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

        var message = new SlackMessage
        {
            Channel = RequireCredential(NetworkCredentialType.Channel),
            // Slack only accepts the first message of a thread here, not another reply
            ThreadTs = parent?.ThreadTs ?? parent?.Ts,
            Text = text,
            Blocks = post.Images.Count == 0 ? null : [
                .. SlackSectionBlock.Divide(text),
                .. await UploadImagesAsync(connected, post.Images, cancellationToken)]
        };

        var posted = await SendAsync(connected, message, cancellationToken);
        foreach (var image in post.Images) { image.Uploaded = true; }
        return new SlackPostReference(posted.Channel, posted.Ts, message.ThreadTs, post);
    }

    /// <summary>Uploads a post's images, once it has checked that they can all be used.</summary>
    private static async Task<IEnumerable<SlackImageBlock>> UploadImagesAsync(SlackClient connected, IList<CommonPostImage> images, CancellationToken cancellationToken)
    {
        var contents = new List<(byte[] Data, string MimeType)>();
        foreach (var image in images)
        {
            if (image.AltText.Length > MaxAltTextLength)
            {
                throw new ArgumentException($"Slack accepts up to {MaxAltTextLength} characters of alt text for an image, and this has {image.AltText.Length}: {image.SourceUrl}");
            }
            var content = await image.ReadAsync(cancellationToken);
            if (content.MimeType is not ("image/png" or "image/jpeg" or "image/gif"))
            {
                throw new ArgumentException($"Slack can only show PNG, JPEG and GIF images: {image.SourceUrl}");
            }
            contents.Add(content);
        }

        var files = await connected.UploadImagesAsync(contents, cancellationToken);
        return images.Zip(files, (image, file) => new SlackImageBlock(image.AltText) { File = file });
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
    /// Deletes a message.
    ///
    /// NB. Its images stay in Slack's storage, and other people may still be able to see them.
    /// </summary>
    /// <returns>Whether it was deleted.</returns>
    public override async Task<bool> DeletePostAsync(INetworkPostReference reference, CancellationToken cancellationToken = default)
    {
        var connected = RequireClient();
        if (reference is not SlackPostReference post)
        {
            throw new ArgumentException($"Not a post from a Slack app: {reference.Network}", nameof(reference));
        }
        await RateLimitAsync(cancellationToken);
        await connected.DeleteMessageAsync(post.Channel, post.Ts, cancellationToken);
        return true;
    }
}
