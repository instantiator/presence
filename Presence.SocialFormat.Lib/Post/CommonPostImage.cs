namespace Presence.SocialFormat.Lib.Post;

/// <summary>A picture to upload with a post, and its description.</summary>
public class CommonPostImage
{
    /// <summary>The address of the image: <c>https://</c> for the web, or <c>file:</c> for a file on this computer.</summary>
    public string? SourceUrl { get; set; }

    /// <summary>Whether the image has been sent to the social network.</summary>
    public bool Uploaded { get; set; }

    /// <summary>Describes the image, for people who can't see it.</summary>
    public required string AltText { get; set; }

    internal static CommonPostImage From(SocialSnippet snippet)
    {
        if (snippet.SnippetType != SnippetType.Image)
        {
            throw new ArgumentException("Snippet must be an image snippet");
        }

        if (string.IsNullOrWhiteSpace(snippet.Text))
        {
            throw new ArgumentException("Image snippet must provide alt text");
        }

        return new CommonPostImage
        {
            SourceUrl = snippet.Reference,
            AltText = snippet.Text,
        };
    }

    internal static CommonPostImage From(SocialSnippetImage snippetImage)
    {
        if (string.IsNullOrWhiteSpace(snippetImage.Alt))
        {
            throw new ArgumentException("Image must provide alt text");
        }

        return new CommonPostImage
        {
            SourceUrl = snippetImage.Src,
            AltText = snippetImage.Alt,
        };
    }
}
