using System.Text.Json.Serialization;

namespace Presence.Posting.Lib.Connections.Slack;

/// <summary>What Slack expects to receive, as JSON.</summary>
internal sealed class SlackWebhookPost
{
    /// <summary>The post's text, in Slack's mrkdwn.</summary>
    [JsonPropertyName("text")]
    public required string Text { get; set; }
}
