using System.Net;
using System.Text;
using Presence.Posting.Lib.Constants;
using Presence.Posting.Lib.Helpers;
using Presence.SocialFormat.Lib.Helpers;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Connections.AT;

/// <summary>Posts to an account on an AT Protocol network, such as Bluesky.</summary>
public class ATConnection : AbstractNetworkConnection
{
    private const string DefaultServer = "bsky.social";

    /// <summary>The biggest image that Bluesky accepts, in bytes. It refuses the whole post if one is bigger.</summary>
    private const int MaxImageSize = 2_000_000;

    /// <summary>
    /// The address of an account's server, which can be given with or without <c>https://</c>.
    /// </summary>
    /// <exception cref="ArgumentException">The server given isn't an https address.</exception>
    internal static Uri Server(INetworkAccount? account)
    {
        string? server = null;
        account?.TryGetValue(NetworkCredentialType.Server, out server);
        if (string.IsNullOrWhiteSpace(server)) { server = DefaultServer; }

        return server.ToServerUri(example: DefaultServer);
    }

    private readonly HttpMessageHandler? handler;
    private AtProtoClient? client;

    /// <summary>Creates a connection. It doesn't connect until you ask it to.</summary>
    public ATConnection(ATAccount account) : this(account, null)
    {
    }

    /// <param name="account">The account to connect to.</param>
    /// <param name="handler">Replaces the network, for testing.</param>
    internal ATConnection(ATAccount account, HttpMessageHandler? handler) : base(account)
    {
        this.handler = handler;
    }

    /// <summary>The handle of the signed-in account.</summary>
    internal string? Author => client?.Session?.Handle;

    /// <inheritdoc/>
    public override bool Connected => client?.Session != null;

    /// <inheritdoc/>
    protected override TimeSpan MinInterval => TimeSpan.FromSeconds(1);

    /// <inheritdoc/>
    protected override async Task<bool> ConnectImplementationAsync(INetworkAccount account, CancellationToken cancellationToken)
    {
        client?.Dispose();
        client = new AtProtoClient(Server(account), handler);

        await client.SignInAsync(
            RequireCredential(NetworkCredentialType.AccountName),
            RequireCredential(NetworkCredentialType.AppPassword),
            cancellationToken);

        return Connected;
    }

    /// <inheritdoc/>
    protected override async Task DisconnectImplementationAsync()
    {
        client?.Dispose();
        client = null;
    }

    private AtProtoClient RequireClient()
        => Connected && client != null ? client : throw NotConnected();

    /// <inheritdoc/>
    public override async Task<INetworkPostReference> PostAsync(CommonPost post, INetworkPostReference? replyTo = default, CancellationToken cancellationToken = default)
    {
        var author = Author ?? throw NotConnected();
        var warnings = new List<NetworkPostNotification>();
        var uploaded = await UploadImagesAsync(post, warnings, cancellationToken);

        var atPost = new AtPost(post.ComposeText(), DateTime.UtcNow)
        {
            Facets = GetFacets(post),
            Embed = uploaded.Count > 0 ? new AtImagesEmbed([.. uploaded.Select(upload => upload.Uploaded)]) : null,
            Reply = CreateReply(replyTo as ATPostReference),
        };
        AtRecordRef created;
        try
        {
            created = await AtPostAsync(atPost, cancellationToken);
        }
        catch (HttpRequestException e) when (e.StatusCode == HttpStatusCode.BadRequest && uploaded.Count > 0 && MaySkipImages(post))
        {
            // The server posts nothing when it refuses, so this doesn't post it twice. It doesn't reliably say which image was the problem
            foreach (var (image, _) in uploaded)
            {
                image.Uploaded = false;
                warnings.Add(ImageRefused(image, $"The server refused this post's images. {e.Message}"));
            }
            created = await AtPostAsync(atPost with { Embed = null }, cancellationToken);
        }
        return new ATPostReference(created.Uri, created.Cid, Server(Account).Host, author, post, warnings) { Root = atPost.Reply?.Root };
    }

    /// <summary>
    /// Places a reply in its parent's thread, which the parent started if it has no root of its own.
    /// </summary>
    private static AtReply? CreateReply(ATPostReference? replyTo)
    {
        if (replyTo == null) { return null; }
        var parent = new AtRecordRef(replyTo.Uri, replyTo.Cid);
        return new AtReply(replyTo.Root ?? parent, parent);
    }

    /// <summary>Uploads a post's images.</summary>
    /// <param name="post">The post.</param>
    /// <param name="warnings">Gains a warning for each image that's left out, if the account's settings allow that.</param>
    /// <param name="cancellationToken">Stops reading and uploading.</param>
    private async Task<List<(CommonPostImage Image, AtImage Uploaded)>> UploadImagesAsync(CommonPost post, List<NetworkPostNotification> warnings, CancellationToken cancellationToken)
    {
        var uploaded = new List<(CommonPostImage Image, AtImage Uploaded)>();
        foreach (var image in post.Images)
        {
            var (data, mimeType) = await image.ReadAsync(cancellationToken);
            if (data.Length > MaxImageSize)
            {
                var problem = $"Bluesky accepts images of up to {MaxImageSize} bytes, and this has {data.Length}";
                if (!MaySkipImages(post)) { throw new ArgumentException($"{problem}: {image.SourceUrl}"); }
                warnings.Add(ImageRefused(image, $"{problem}."));
                continue;
            }

            try
            {
                uploaded.Add((image, await UploadImage(image, data, mimeType, cancellationToken)));
            }
            catch (HttpRequestException e) when (MaySkipImages(post)
                && e.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.RequestEntityTooLarge or HttpStatusCode.UnsupportedMediaType)
            {
                warnings.Add(ImageRefused(image, $"The server refused it. {e.Message}"));
            }
        }
        return uploaded;
    }

    internal async Task<AtImage> UploadImage(CommonPostImage image, byte[] data, string mimeType, CancellationToken cancellationToken = default)
    {
        var connected = RequireClient();
        await RateLimitAsync(cancellationToken);
        var blob = await connected.UploadBlobAsync(data, mimeType, cancellationToken);
        image.Uploaded = true;
        return new AtImage(blob, image.AltText);
    }

    /// <summary>
    /// Marks the links and tags in a post's text. Their positions are counted in bytes, as UTF-8.
    /// </summary>
    internal static List<AtFacet> GetFacets(CommonPost post)
    {
        var facets = new List<AtFacet>();
        var end = 0;
        foreach (var (snippet, text) in post.Compose())
        {
            var start = end;
            end += Encoding.UTF8.GetByteCount(text);
            switch (snippet?.SnippetType)
            {
                case SnippetType.Link:
                    snippet.Reference.RequireText("Link reference");
                    facets.Add(new AtFacet(new AtByteSlice(start, end), [AtFacetFeature.ForLink(snippet.Reference)]));
                    break;
                case SnippetType.Tag:
                    // The post's text always shows the #, so the range includes it, but the tag itself must not
                    var tag = snippet.Text?.TrimStart('#');
                    tag.RequireText("Tag text");
                    facets.Add(new AtFacet(new AtByteSlice(start, end), [AtFacetFeature.ForTag(tag)]));
                    break;
            }
        }
        return facets;
    }

    internal async Task<AtRecordRef> AtPostAsync(AtPost post, CancellationToken cancellationToken = default)
    {
        var connected = RequireClient();
        await RateLimitAsync(cancellationToken);
        return await connected.CreatePostAsync(post);
    }

    /// <inheritdoc/>
    public override async Task<bool> DeletePostAsync(INetworkPostReference reference, CancellationToken cancellationToken = default)
    {
        var connected = RequireClient();
        if (reference is not ATPostReference atReference)
        {
            throw new ArgumentException($"Not an AT post reference: {reference.Network}", nameof(reference));
        }
        await RateLimitAsync(cancellationToken);
        await connected.DeletePostAsync(atReference.RKey, cancellationToken);
        return true;
    }
}