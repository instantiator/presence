namespace Presence.SocialFormat.Lib.Constants;

/// <summary>Ways to write a request for a thread.</summary>
public enum ThreadCompositionRequestInputFormat
{
    /// <summary>JSON, with the properties of a <see cref="DTO.ThreadCompositionRequest"/>.</summary>
    JSON,

    /// <summary>Simplified markdown, as read by <see cref="IO.Text.MarkdownFormatParser"/>.</summary>
    MD
}
