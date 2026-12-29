using System.Text.Json.Serialization;

namespace Presence.Posting.Lib.Connections.Slack;

public class SlackWebhookPost
{
    /// <summary>The post's text, in Slack's mrkdwn.</summary>
    [JsonPropertyName("text")]
    public required string Text { get; set; }
}
