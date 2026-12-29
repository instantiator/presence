namespace Presence.SocialFormat.Lib.Post
{
    /// <summary>A picture to upload with whichever post its snippet ends up in, and its description.</summary>
    public class SocialSnippetImage
    {
        /// <summary>The address of the image: <c>https://</c> for the web, or <c>file:</c> for a file on this computer.</summary>
        public required string Src { get; set; }

        /// <summary>Describes the image, for people who can't see it. Composing fails if it's blank.</summary>
        public required string Alt { get; set; }
    }
}
