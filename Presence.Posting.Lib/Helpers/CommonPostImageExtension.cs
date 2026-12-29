using Presence.SocialFormat.Lib.Helpers;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Helpers;

internal static class CommonPostImageExtension
{
    /// <summary>Reads an image from its file or web address, ready to upload.</summary>
    /// <exception cref="ArgumentException">It can't be found, or isn't an image.</exception>
    internal static async Task<(byte[] Data, string MimeType)> ReadAsync(this CommonPostImage image, CancellationToken cancellationToken)
    {
        var src = image.SourceUrl.ToUri() ?? throw new ArgumentException($"Could not parse image uri: {image.SourceUrl}", nameof(image));
        var metadata = await src.GetMetadataAsync(cancellationToken);
        if (!metadata.IsImage) { throw new ArgumentException($"Uri target is not an image: {src}", nameof(image)); }
        if (!metadata.IsFile && !metadata.IsHttp) { throw new ArgumentException($"Uri is neither file or link {src}", nameof(image)); }
        if (!metadata.Exists) { throw new ArgumentException($"Image not found: {src}", nameof(image)); }
        var mimeType = metadata.MimeType ?? throw new ArgumentException($"Could not determine the image type: {src}", nameof(image));

        using var stream = await src.GetStreamAsync(cancellationToken);
        using var data = new MemoryStream();
        await stream.CopyToAsync(data, cancellationToken);
        return (data.ToArray(), mimeType);
    }
}
