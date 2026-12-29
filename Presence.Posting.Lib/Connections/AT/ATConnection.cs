using System.Diagnostics.CodeAnalysis;
using System.Text;
using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Helpers;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Connections.AT;

public class ATConnection : AbstractNetworkConnection
{
    private const int RATE_ms = 1000;

    public static Uri Server(INetworkAccount? account)
        => account?.ContainsKey(NetworkCredentialType.Server) == true && !string.IsNullOrWhiteSpace(account[NetworkCredentialType.Server])
            ? new Uri("https://" + account[NetworkCredentialType.Server])
            : new Uri("https://bsky.social");

    private readonly HttpMessageHandler? handler;
    private AtProtoClient? client;

    [SetsRequiredMembers]
    public ATConnection(ATAccount account) : this(account, null)
    {
    }

    /// <param name="account">The account to connect to.</param>
    /// <param name="handler">Replaces the network, for testing.</param>
    [SetsRequiredMembers]
    internal ATConnection(ATAccount account, HttpMessageHandler? handler) : base(account)
    {
        this.handler = handler;
    }

    /// <summary>The handle of the signed-in account.</summary>
    public string? Author => client?.Session?.Handle;

    public override bool Connected => client?.Session != null;

    protected override async Task RateLimitImplementationAsync(DateTime? lastAction)
    {
        if (lastAction == null) { return; }
        var now = DateTime.Now;
        var elapsed = now - lastAction.Value;
        if (elapsed.TotalMilliseconds < RATE_ms)
        {
            var delay = RATE_ms - elapsed.TotalMilliseconds;
            await Task.Delay((int)delay);
        }
    }

    protected override async Task<bool> ConnectImplementationAsync(INetworkAccount account)
    {
        client?.Dispose();
        client = new AtProtoClient(Server(account), handler);

        await RateLimitAsync();
        await client.SignInAsync(
            RequireCredential(account, NetworkCredentialType.AccountName),
            RequireCredential(account, NetworkCredentialType.AppPassword));

        return Connected;
    }

    protected override async Task DisconnectImplementationAsync()
    {
        client?.Dispose();
        client = null;
    }

    private static string RequireCredential(INetworkAccount account, NetworkCredentialType type)
        => account.TryGetValue(type, out var value) && !string.IsNullOrWhiteSpace(value)
            ? value
            : throw new ArgumentException($"Missing credential: {type}", nameof(account));

    private AtProtoClient RequireClient()
        => Connected && client != null ? client : throw NotConnected();

    private static InvalidOperationException NotConnected() => new("Not connected: call ConnectAsync first");

    public override async Task<INetworkPostReference> PostAsync(CommonPost post, INetworkPostReference? replyTo = default)
    {
        var author = Author ?? throw NotConnected();
        var images = await Task.WhenAll(post.Images.Select(UploadImage));
        var atPost = new AtPost(post.ComposeText(), DateTime.UtcNow)
        {
            Facets = GetFacets(post),
            Embed = images.Length > 0 ? new AtImagesEmbed(images) : null,
            Reply = CreateReply(replyTo as ATPostReference),
        };
        var created = await AtPostAsync(atPost);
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

    internal async Task<AtImage> UploadImage(CommonPostImage cpi)
    {
        var uri = cpi.SourceUrl.ToUri();
        if (uri == null) { throw new ArgumentException($"Could not parse image uri: {cpi.SourceUrl}", nameof(cpi)); }
        var image = await UploadImage(uri, cpi.AltText);
        cpi.Uploaded = true;
        return image;
    }

    private async Task<AtImage> UploadImage(Uri src, string alt)
    {
        var connected = RequireClient();
        var metadata = src.GetMetadata();
        if (!metadata.IsImage) { throw new ArgumentException($"Uri target is not an image: {src}", nameof(src)); }
        if (!metadata.IsFile && !metadata.IsHttp) { throw new ArgumentException($"Uri is neither file or link {src}", nameof(src)); }
        if (!metadata.Exists) { throw new ArgumentException($"Image not found: {src}", nameof(src)); }
        var mimeType = metadata.MimeType ?? throw new ArgumentException($"Could not determine the image type: {src}", nameof(src));

        using var httpClient = new HttpClient();
        using var stream = await src.GetStreamAsync(metadata, httpClient);
        using var data = new MemoryStream();
        await stream.CopyToAsync(data);

        await RateLimitAsync();
        return new AtImage(await connected.UploadBlobAsync(data.ToArray(), mimeType), alt);
    }

    internal static List<AtFacet> GetFacets(CommonPost post)
    {
        var facets = new List<AtFacet>();
        var allItems = post.Compose().Select((pair, index) => new { pair, index });
        foreach (var item in allItems)
        {
            var type = item.pair.Item1?.SnippetType;
            var reference = item.pair.Item1?.Reference;
            var text = item.pair.Item1?.Text;
            var position = Encoding.Default.GetBytes(string.Join(string.Empty, allItems.Take(item.index).Select(d => d.pair.Item2))).Length;
            var length = Encoding.Default.GetBytes(item.pair.Item2).Length;

            switch (type)
            {
                case SnippetType.Link:
                    reference.RequireText("Link reference");
                    facets.Add(new AtFacet(new AtByteSlice(position, position + length), [AtFacetFeature.ForLink(reference)]));
                    break;
                case SnippetType.Tag:
                    text.RequireText("Tag text");
                    // The tag .Text does not contain the # prefix, which is correct for the facet.
                    // The strings found in allData come from CommonPost.Compose, which does contain the prefix, which is correct.
                    facets.Add(new AtFacet(new AtByteSlice(position, position + length), [AtFacetFeature.ForTag(text)]));
                    break;
            }
        }
        return facets;
    }

    internal async Task<AtRecordRef> AtPostAsync(AtPost post)
    {
        var connected = RequireClient();
        await RateLimitAsync();
        return await connected.CreatePostAsync(post);
    }

    public override async Task<bool> DeletePostAsync(INetworkPostReference reference)
    {
        var connected = RequireClient();
        await RateLimitAsync();
        if (reference is not ATPostReference atReference)
        {
            throw new ArgumentException($"Not an AT post reference: {reference.Network}", nameof(reference));
        }
        await connected.DeletePostAsync(atReference.RKey);
        return true;
    }
}