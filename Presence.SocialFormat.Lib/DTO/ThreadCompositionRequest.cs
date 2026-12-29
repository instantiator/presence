using Presence.SocialFormat.Lib.Helpers;
using Presence.SocialFormat.Lib.Post;

namespace Presence.SocialFormat.Lib.DTO;

public class ThreadCompositionRequest
{
    public IEnumerable<SocialSnippet> Message { get; set; } = new List<SocialSnippet>();
    public IEnumerable<SocialSnippet> Tags { get; set; } = new List<SocialSnippet>();

    /// <summary>
    /// Checks, using the network, that every link and image in the message exists.
    ///
    /// An image that turns out to be something else, eg. a web page, becomes a link to it.
    ///
    /// NB. An address that is its own text, as when written by itself, is not checked.
    /// </summary>
    /// <exception cref="InvalidDataException">A link or image doesn't exist.</exception>
    /// <exception cref="HttpRequestException">A site didn't answer.</exception>
    public async Task CheckLinksAsync(CancellationToken cancellationToken = default)
    {
        // Read once, so that changes to the snippets are kept
        Message = Message.ToList();
        foreach (var snippet in Message.Where(s => s.SnippetType is SnippetType.Link or SnippetType.Image && s.Reference != s.Text))
        {
            var uri = snippet.Reference.ToUri() ?? throw new InvalidDataException($"Link address isn't valid: {snippet.Reference}");
            var metadata = await uri.GetMetadataAsync(cancellationToken);
            if (!metadata.Exists) { throw new InvalidDataException($"Link not found: {uri}"); }
            if (!metadata.IsImage) { snippet.SnippetType = SnippetType.Link; }
        }
    }
}
