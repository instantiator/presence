using System.Text.Json.Serialization;

namespace Presence.Posting.Lib.Connections.Slack;

/// <summary>What Slack expects to receive, as JSON.</summary>
internal sealed class SlackWebhookPost
{
    /// <summary>The post's text, in Slack's mrkdwn.</summary>
    [JsonPropertyName("text")]
    public required string Text { get; set; }

    /// <summary>
    /// What Slack shows in place of the text, which it then uses for notifications and screen readers.
    ///
    /// Left out of the JSON if null, so that Slack shows the text.
    /// </summary>
    [JsonPropertyName("blocks")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<SlackBlock>? Blocks { get; init; }
}
