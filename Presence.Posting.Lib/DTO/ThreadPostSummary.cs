using System.Text.Json.Serialization;
using Presence.Posting.Lib.Connections;
using Presence.SocialFormat.Lib.Networks;

namespace Presence.Posting.Lib.DTO;

/// <summary>What happened when a thread was posted to one account.</summary>
public class ThreadPostSummary
{
    /// <summary>Your own name for the account, eg. <c>TEST1</c>.</summary>
    public required string AccountPrefix { get; init; }

    /// <summary>Where the account is, eg. <see cref="SocialNetwork.AT"/> for Bluesky.</summary>
    [JsonConverter(typeof(JsonStringEnumConverter))]
    public required SocialNetwork Network { get; init; }

    /// <summary>Whether the whole thread was posted.</summary>
    public bool Success { get; init; }

    /// <summary>What the network calls each post that was sent, in order. If posting failed part way, these are the posts before the problem.</summary>
    public IEnumerable<IDictionary<string, string?>>? PostReferences { get; init; }

    /// <summary>How many were sent, even if the thread then failed. Null if posting never began.</summary>
    public int? Posts { get; init; }

    /// <summary>Anything to know about how the posts were sent, eg. that an image was left out. Null if posting never began.</summary>
    public IEnumerable<NetworkPostNotification>? Notifications { get; init; }

    /// <summary>Why posting failed. Null if it succeeded.</summary>
    [JsonIgnore]
    public Exception? Exception { get; init; }

    /// <summary>The kind of error, eg. <c>HttpRequestException</c>. Null if it succeeded.</summary>
    public string? ExceptionType => Exception?.GetType().Name;

    /// <summary>The error's message. Null if it succeeded.</summary>
    public string? ExceptionMessage => Exception?.Message;
}