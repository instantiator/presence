using System.Text.Json.Serialization;

namespace Presence.Posting.Lib.Connections;

/// <summary>What a notification is about.</summary>
public enum NetworkPostNotificationType
{
    /// <summary>Uploading an image.</summary>
    ImageUpload,

    /// <summary>A hashtag that the network won't show as you wrote it.</summary>
    Hashtag,

    /// <summary>A setting that had no effect.</summary>
    Setting
}

/// <summary>How much a notification matters.</summary>
public enum NetworkPostNotificationSeverity
{
    /// <summary>
    /// Something expected, that the user will want to know about, has happened.
    /// </summary>
    Info,
    /// <summary>
    /// Something will lead to an undesired outcome, but the application was able to continue.
    /// </summary>
    Warning,
    /// <summary>
    /// Something unexpected has happened which may affect the success of this operation. The application was able to continue.
    /// </summary>
    Error,
}

/// <summary>Something to know about how a post was sent, eg. that an image was left out.</summary>
public class NetworkPostNotification
{
    /// <summary>What happened.</summary>
    public string? Message { get; init; }

    /// <summary>What this is about.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public NetworkPostNotificationType NotificationType { get; init; }

    /// <summary>How much this matters.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public NetworkPostNotificationSeverity Severity { get; init; }
}