using System.Text.RegularExpressions;
using Presence.Posting.Lib.Constants;
using Presence.Posting.Lib.Helpers;
using Presence.SocialFormat.Lib.Networks.Discord;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Connections.Discord;

/// <summary>
/// Posts to a Discord channel through a webhook.
///
/// If the channel is a forum, each thread starts a forum post there, with a title, and the rest of the thread goes inside it.
/// </summary>
public partial class DiscordWebhookConnection : AbstractNetworkConnection
{
    private readonly HttpMessageHandler? handler;
    private DiscordWebhookClient? client;
    private DiscordWebhook? webhook;

    /// <summary>Whether the settings say that the channel is a forum, or null if they don't say.</summary>
    private bool? forum;

    /// <summary>Creates a connection. It doesn't connect until you ask it to.</summary>
    public DiscordWebhookConnection(DiscordWebhookAccount account) : this(account, null)
    {
    }

    /// <param name="account">The account to connect to.</param>
    /// <param name="handler">Replaces the network, for testing.</param>
    internal DiscordWebhookConnection(DiscordWebhookAccount account, HttpMessageHandler? handler) : base(account)
    {
        this.handler = handler;
    }

    /// <inheritdoc/>
    public override bool Connected => webhook != null;

    /// <inheritdoc/>
    protected override TimeSpan MinInterval => TimeSpan.FromSeconds(1);

    /// <summary>The path of a webhook, eg. <c>/api/webhooks/123/token</c>. Not one that ends in <c>/slack</c>, which expects Slack's messages.</summary>
    [GeneratedRegex(@"^/api/(v\d+/)?webhooks/\d+/[\w-]+/?$")]
    private static partial Regex WebhookPath();

    /// <inheritdoc/>
    protected override async Task<bool> ConnectImplementationAsync(INetworkAccount account, CancellationToken cancellationToken)
    {
        await DisconnectImplementationAsync();
        if (!Uri.TryCreate(RequireCredential(NetworkCredentialType.IncomingWebhookUrl), UriKind.Absolute, out var address)
            || address.Scheme != Uri.UriSchemeHttps
            || !WebhookPath().IsMatch(address.PathAndQuery))
        {
            throw new ArgumentException($"Invalid credential: {NetworkCredentialType.IncomingWebhookUrl}. It should be the address copied from Discord, eg. https://discord.com/api/webhooks/<id>/<token>");
        }

        forum = Setting(NetworkCredentialType.Forum) is { } setting ? setting == "true" : null;
        client = new DiscordWebhookClient(address, Time, handler);
        webhook = await client.CheckAsync(cancellationToken);
        return Connected;
    }

    /// <summary>The name of the setting for <see cref="forum"/>, for errors.</summary>
    private string ForumSetting => $"{Prefix}_{Network}_{NetworkCredentialType.Forum}";

    /// <inheritdoc/>
    protected override async Task DisconnectImplementationAsync()
    {
        webhook = null;
        client?.Dispose();
        client = null;
    }

    // A webhook can't reply, so replyTo only says which forum post to continue (see #73)
    /// <inheritdoc/>
    public override async Task<INetworkPostReference> PostAsync(CommonPost post, INetworkPostReference? replyTo = null, CancellationToken cancellationToken = default)
    {
        if (client == null || webhook == null) { throw NotConnected(); }

        var text = DiscordMarkdown.Compose(post);
        var images = new List<(byte[] Data, string MimeType)>();
        foreach (var image in post.Images) { images.Add(await image.ReadAsync(cancellationToken)); }

        var message = new DiscordMessage(
            string.IsNullOrWhiteSpace(text) ? null : text,
            images.Count == 0 ? null : post.Images.Select((image, id) => new DiscordAttachment(id, image.AltText)).ToList(),
            Flags: Setting(NetworkCredentialType.Silent) == "true" ? DiscordMessage.Silent : null);

        var threadId = (replyTo as DiscordWebhookPostReference)?.ThreadId;
        var needsTitle = forum == true && threadId == null;
        var warnings = new List<NetworkPostNotification>();
        DiscordSentMessage sent;
        try
        {
            sent = await SendAsync(needsTitle);
        }
        catch (HttpRequestException e) when (forum == null && threadId == null && DiscordWebhookClient.IsForum(e))
        {
            // nothing was posted, so this doesn't post it twice
            needsTitle = true;
            sent = await SendAsync(needsTitle);
        }
        catch (HttpRequestException e) when (forum != null && (DiscordWebhookClient.IsForum(e) || DiscordWebhookClient.IsNotForum(e)))
        {
            var problem = forum.Value ? "This webhook doesn't belong to a forum" : "This webhook belongs to a forum";
            throw new HttpRequestException($"{problem}. Change {ForumSetting} to {(forum.Value ? "false" : "true")}, or remove it.", e, e.StatusCode);
        }
        foreach (var image in post.Images) { image.Uploaded = images.Count > 0; }

        return new DiscordWebhookPostReference(sent.Id, $"https://discord.com/channels/{webhook.GuildId}/{sent.ChannelId}/{sent.Id}", post, warnings, needsTitle ? sent.ChannelId : threadId);

        async Task<DiscordSentMessage> SendAsync(bool withTitle)
        {
            try
            {
                return await SendOnceAsync(withTitle);
            }
            catch (HttpRequestException e) when (images.Count > 0 && DiscordWebhookClient.RefusedImages(e) && MaySkipImages(post))
            {
                // Discord posts nothing when it refuses, so this doesn't post it twice. It doesn't reliably say which image was the problem
                foreach (var image in post.Images) { SkipImage(post, image, $"Discord didn't accept this post's images. {e.Message}", warnings); }
                images.Clear();
                message = message with { Attachments = null };
                return await SendOnceAsync(withTitle);
            }
        }

        async Task<DiscordSentMessage> SendOnceAsync(bool withTitle)
        {
            var titled = message with { ThreadName = withTitle ? DiscordMarkdown.ComposeTitle(post) : null };
            await RateLimitAsync(cancellationToken);
            return await client.PostAsync(titled, images, threadId, cancellationToken);
        }
    }

    /// <inheritdoc/>
    public override async Task<bool> DeletePostAsync(INetworkPostReference reference, CancellationToken cancellationToken = default)
    {
        if (client == null || webhook == null) { throw NotConnected(); }
        if (reference is not DiscordWebhookPostReference post)
        {
            throw new ArgumentException($"Not a Discord post reference: {reference.Network}", nameof(reference));
        }
        await RateLimitAsync(cancellationToken);
        await client.DeleteAsync(post.Id, post.ThreadId, cancellationToken);
        return true;
    }
}
