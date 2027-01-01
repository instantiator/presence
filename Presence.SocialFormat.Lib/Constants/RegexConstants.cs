namespace Presence.SocialFormat.Lib.Constants;

/// <summary>Regular expression patterns for the markdown and tag syntax Presence understands.</summary>
internal static class RegexConstants
{
    /// <summary>An address up to the first space or unmatched closing bracket, as in <c>(see https://example.com/a_(b))</c>.</summary>
    private const string Address = @"(?:[^\s()]|\([^\s()]*\)?)+";

    /// <summary>A markdown link: <c>[text](uri)</c>. The text may contain a pair of square brackets.</summary>
    public const string MdLinkRegex = @"\[(?<text>(?:[^\[\]]|\[[^\[\]]*\])+)\]\((?<uri>" + Address + @")\)";

    /// <summary>A web address by itself, without any punctuation that follows it.</summary>
    public const string WebAddressRegex = "(?<address>(?i:https?)://" + Address + @"(?<![.,;:!?…'""’”\]>*]))";

    /// <summary>
    /// A hashtag: <c>#tag</c>.
    ///
    /// NB. <c>\w</c> leaves out some vowel signs (<c>\p{M}</c>), and the invisible characters that shape some letters, so they're listed here.
    /// </summary>
    public const string TagRegex = @"#(?<tag>[\w\p{M}\u200c\u200d-]+)";
}
