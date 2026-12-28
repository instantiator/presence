using System.Text.Json;
using System.Text.Json.Serialization;

namespace Presence.Posting.Lib.Connections.AT;

/// <summary>A signed-in session (com.atproto.server.createSession and refreshSession).</summary>
internal sealed record AtSession(string AccessJwt, string RefreshJwt, string Handle, string Did)
{
    /// <summary>Hides the tokens, which a record would otherwise print.</summary>
    public override string ToString() => $"{nameof(AtSession)} {{ {Handle} }}";
}

/// <summary>Identifies an exact version of a record (com.atproto.repo.strongRef).</summary>
internal sealed record AtRecordRef(string Uri, string Cid);

/// <summary>Places a post in a thread (app.bsky.feed.post#replyRef).</summary>
internal sealed record AtReply(AtRecordRef Root, AtRecordRef Parent);

/// <summary>A post record (app.bsky.feed.post).</summary>
internal sealed record AtPost(string Text, DateTime CreatedAt)
{
    /// <summary>The collection that posts are stored in, which is also their record type.</summary>
    public const string Collection = "app.bsky.feed.post";

    [JsonPropertyName("$type")]
    public string Type { get; } = Collection;
    public IReadOnlyList<AtFacet>? Facets { get; init; }
    public AtImagesEmbed? Embed { get; init; }
    public AtReply? Reply { get; init; }
}

/// <summary>Annotates part of a post's text (app.bsky.richtext.facet).</summary>
internal sealed record AtFacet(AtByteSlice Index, IReadOnlyList<AtFacetFeature> Features);

/// <summary>A range of the UTF-8 encoded text: the start is inclusive, and the end is exclusive.</summary>
internal sealed record AtByteSlice(int ByteStart, int ByteEnd);

/// <summary>What a facet does: links to a <paramref name="Uri"/>, or marks a <paramref name="Tag"/>.</summary>
internal sealed record AtFacetFeature([property: JsonPropertyName("$type")] string Type, string? Uri = null, string? Tag = null)
{
    public static AtFacetFeature ForLink(string uri) => new("app.bsky.richtext.facet#link", Uri: uri);
    public static AtFacetFeature ForTag(string tag) => new("app.bsky.richtext.facet#tag", Tag: tag);
}

/// <summary>Images attached to a post (app.bsky.embed.images).</summary>
internal sealed record AtImagesEmbed(IReadOnlyList<AtImage> Images)
{
    [JsonPropertyName("$type")]
    public string Type { get; } = "app.bsky.embed.images";
}

/// <summary>An uploaded image. The server's blob description must be sent back exactly as received.</summary>
internal sealed record AtImage([property: JsonPropertyName("image")] JsonElement Blob, string Alt);
