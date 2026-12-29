using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Presence.Posting.Lib.Connections.Slack;

/// <summary>A part of a message, see <see href="https://docs.slack.dev/reference/block-kit/blocks"/>.</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(SlackSectionBlock), "section")]
[JsonDerivedType(typeof(SlackImageBlock), "image")]
internal abstract record SlackBlock;

/// <summary>An image, and a description for people who can't see it.</summary>
internal sealed record SlackImageBlock([property: JsonPropertyName("alt_text")] string AltText) : SlackBlock
{
    /// <summary>The address of an image on the web, unless <see cref="File"/> is set.</summary>
    [JsonPropertyName("image_url")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ImageUrl { get; init; }

    /// <summary>An image that was uploaded to Slack, unless <see cref="ImageUrl"/> is set.</summary>
    [JsonPropertyName("slack_file")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SlackFile? File { get; init; }
}

/// <summary>Identifies a file in Slack's own storage.</summary>
internal sealed record SlackFile([property: JsonPropertyName("id")] string Id);

/// <summary>Text in Slack's mrkdwn.</summary>
internal sealed record SlackText([property: JsonPropertyName("text")] string Text)
{
    /// <summary>Tells Slack how to read the text.</summary>
    [JsonPropertyName("type")]
    public string Type { get; } = "mrkdwn";

    /// <summary>
    /// Stops Slack turning plain text such as <c>@here</c> or <c>#general</c> into mentions and links, as it doesn't in a post without blocks.
    /// </summary>
    [JsonPropertyName("verbatim")]
    public bool Verbatim { get; } = true;
}

/// <summary>Some of the message's text.</summary>
internal sealed partial record SlackSectionBlock([property: JsonPropertyName("text")] SlackText Text) : SlackBlock
{
    /// <summary>The most text that Slack accepts in one section.</summary>
    private const int MaxLength = 3000;

    /// <summary>What can't be divided: a link, an escaped character such as <c>&amp;amp;</c>, or any other character.</summary>
    [GeneratedRegex(@"<[^>]*>|&\w+;|[\uD800-\uDBFF]?.", RegexOptions.Singleline)]
    private static partial Regex Pieces();

    /// <summary>
    /// Divides a post's text into as many sections as it needs, between lines if possible, or else between words.
    /// </summary>
    /// <returns>The sections, or none if there's no text.</returns>
    public static IEnumerable<SlackSectionBlock> Divide(string mrkdwn)
    {
        var rest = mrkdwn.Trim();
        while (rest.Length > MaxLength)
        {
            var pieces = Pieces().Matches(rest).TakeWhile(piece => piece.Index + piece.Length <= MaxLength).ToList();
            var gap = pieces.FindLast(piece => piece.Value == "\n") ?? pieces.FindLast(piece => piece.Value == " ");
            // NB. If a link is too long by itself, it's sent as it is, for Slack to refuse
            var end = gap?.Index ?? pieces.Sum(piece => piece.Length);
            if (end == 0) { break; }

            yield return new(new SlackText(rest[..end]));
            rest = rest[end..].Trim();
        }
        if (rest.Length > 0) { yield return new(new SlackText(rest)); }
    }
}
