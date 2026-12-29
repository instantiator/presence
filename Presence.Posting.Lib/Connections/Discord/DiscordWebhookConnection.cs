using System.Text.RegularExpressions;
using Presence.Posting.Lib.Constants;
using Presence.Posting.Lib.Helpers;
using Presence.SocialFormat.Lib.Networks.Discord;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Connections.Discord;

/// <summary>Posts to a Discord channel through a webhook.</summary>
public partial class DiscordWebhookConnection : AbstractNetworkConnection
{
    private readonly HttpMessageHandler? handler;
    private DiscordWebhookClient? client;
    private DiscordWebhook? webhook;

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

        client = new DiscordWebhookClient(address, Time, handler);
        webhook = await client.CheckAsync(cancellationToken);
        return Connected;
    }

    /// <inheritdoc/>
    protected override async Task DisconnectImplementationAsync()
    {
        webhook = null;
        client?.Dispose();
        client = null;
    }

    // A webhook can't reply, so this ignores replyTo (see #73)
    /// <inheritdoc/>
    public override async Task<INetworkPostReference> PostAsync(CommonPost post, INetworkPostReference? replyTo = null, CancellationToken cancellationToken = default)
    {
        if (client == null || webhook == null) { throw NotConnected(); }

        var text = DiscordMarkdown.Compose(post);
        var images = new List<(byte[] Data, string MimeType)>();
        foreach (var image in post.Images) { images.Add(await image.ReadAsync(cancellationToken)); }

        var message = new DiscordMessage(
            string.IsNullOrWhiteSpace(text) ? null : text,
            images.Count == 0 ? null : post.Images.Select((image, id) => new DiscordAttachment(id, image.AltText)).ToList());

        await RateLimitAsync(cancellationToken);
        var sent = await client.PostAsync(message, images, cancellationToken);
        foreach (var image in post.Images) { image.Uploaded = true; }

        return new DiscordWebhookPostReference(sent.Id, $"https://discord.com/channels/{webhook.GuildId}/{sent.ChannelId}/{sent.Id}", post);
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
        await client.DeleteAsync(post.Id, cancellationToken);
        return true;
    }
}
