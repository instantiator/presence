namespace Presence.SocialFormat.Lib.Constants;

/// <summary>Ways to write composed threads.</summary>
public enum OutputFormat
{
    /// <summary>JSON that can be read back, as Presence's posting tool does.</summary>
    JSON,

    /// <summary>Markdown, with a heading for each network.</summary>
    MD,

    /// <summary>A plain text summary, for a person to check.</summary>
    HR
}
