using System.Text.Json.Serialization;

namespace Presence.Posting.Lib.Connections.Slack;

/// <summary>What Slack expects to receive, as JSON.</summary>
internal sealed record SlackMessage
{
    /// <summary>Where to post it: a channel's name or ID. Null for a webhook, which has a channel of its own.</summary>
    [JsonPropertyName("channel")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Channel { get; init; }

    /// <summary>The first message of the thread that this replies to, or null if it isn't a reply.</summary>
    [JsonPropertyName("thread_ts")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? ThreadTs { get; init; }

    /// <summary>The post's text, in Slack's mrkdwn.</summary>
    [JsonPropertyName("text")]
    public required string Text { get; init; }

    /// <summary>
    /// What Slack shows in place of the text, which it then uses for notifications and screen readers.
    ///
    /// Left out of the JSON if null, so that Slack shows the text.
    /// </summary>
    [JsonPropertyName("blocks")]
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public IReadOnlyList<SlackBlock>? Blocks { get; init; }
}
