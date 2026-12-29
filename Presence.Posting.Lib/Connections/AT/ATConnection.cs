using System.Text;
using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Helpers;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Connections.AT;

/// <summary>Posts to an account on an AT Protocol network, such as Bluesky.</summary>
public class ATConnection : AbstractNetworkConnection
{
    private const string DefaultServer = "bsky.social";

    /// <summary>
    /// The address of an account's server, which can be given with or without <c>https://</c>.
    /// </summary>
    /// <exception cref="ArgumentException">The server given isn't an https address.</exception>
    internal static Uri Server(INetworkAccount? account)
    {
        string? server = null;
        account?.TryGetValue(NetworkCredentialType.Server, out server);
        if (string.IsNullOrWhiteSpace(server)) { server = DefaultServer; }

        return Uri.TryCreate(server.Contains("://") ? server : $"https://{server}", UriKind.Absolute, out var address) && address.Scheme == Uri.UriSchemeHttps
            ? address
            : throw new ArgumentException($"Invalid credential: {NetworkCredentialType.Server}. It should be the name of a server, eg. {DefaultServer}");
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
        var images = new List<AtImage>();
        foreach (var image in post.Images)
        {
            images.Add(await UploadImage(image, cancellationToken));
        }

        var atPost = new AtPost(post.ComposeText(), DateTime.UtcNow)
        {
            Facets = GetFacets(post),
            Embed = images.Count > 0 ? new AtImagesEmbed(images) : null,
            Reply = CreateReply(replyTo as ATPostReference),
        };
        var created = await AtPostAsync(atPost, cancellationToken);
        return new ATPostReference(created.Uri, created.Cid, Server(Account).Host, author, post) { Root = atPost.Reply?.Root };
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

    internal async Task<AtImage> UploadImage(CommonPostImage cpi, CancellationToken cancellationToken = default)
    {
        var uri = cpi.SourceUrl.ToUri();
        if (uri == null) { throw new ArgumentException($"Could not parse image uri: {cpi.SourceUrl}", nameof(cpi)); }
        var image = await UploadImage(uri, cpi.AltText, cancellationToken);
        cpi.Uploaded = true;
        return image;
    }

    private async Task<AtImage> UploadImage(Uri src, string alt, CancellationToken cancellationToken)
    {
        var connected = RequireClient();
        var metadata = await src.GetMetadataAsync(cancellationToken);
        if (!metadata.IsImage) { throw new ArgumentException($"Uri target is not an image: {src}", nameof(src)); }
        if (!metadata.IsFile && !metadata.IsHttp) { throw new ArgumentException($"Uri is neither file or link {src}", nameof(src)); }
        if (!metadata.Exists) { throw new ArgumentException($"Image not found: {src}", nameof(src)); }
        var mimeType = metadata.MimeType ?? throw new ArgumentException($"Could not determine the image type: {src}", nameof(src));

        using var stream = await src.GetStreamAsync(cancellationToken);
        using var data = new MemoryStream();
        await stream.CopyToAsync(data, cancellationToken);

        await RateLimitAsync(cancellationToken);
        return new AtImage(await connected.UploadBlobAsync(data.ToArray(), mimeType, cancellationToken), alt);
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