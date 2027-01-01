using System.Text.Json;

namespace Presence.Posting.Lib.Connections.Discord;

/// <summary>What Discord says about a webhook.</summary>
/// <param name="GuildId">The Discord server that the webhook belongs to.</param>
internal sealed record DiscordWebhook(string GuildId);

/// <summary>A message to send. It needs text or an attachment, but not both.</summary>
/// <param name="Content">The text.</param>
/// <param name="Attachments">Describes the images.</param>
/// <param name="ThreadName">The title of the forum post to start. Discord refuses this in an ordinary channel.</param>
/// <param name="Flags">Changes how it's sent, or null. See <see cref="Silent"/>.</param>
internal sealed record DiscordMessage(string? Content, IReadOnlyList<DiscordAttachment>? Attachments, string? ThreadName = null, int? Flags = null)
{
    /// <summary>The flag that stops a message from notifying people. Discord calls it SUPPRESS_NOTIFICATIONS.</summary>
    public const int Silent = 1 << 12;

    /// <summary>Stops text such as <c>@everyone</c> from notifying anyone. It still shows.</summary>
    public DiscordMentions AllowedMentions { get; } = new([]);
}

/// <summary>Which kinds of mention notify people.</summary>
internal sealed record DiscordMentions(IReadOnlyList<string> Parse);

/// <summary>Describes a file that is sent with a message.</summary>
/// <param name="Id">Its position among the files, from 0.</param>
/// <param name="Description">The alt text.</param>
internal sealed record DiscordAttachment(int Id, string Description);

/// <summary>A message that was sent.</summary>
/// <param name="Id">Discord's id for the message.</param>
/// <param name="ChannelId">Where it is. In a forum, that's the forum post.</param>
internal sealed record DiscordSentMessage(string Id, string ChannelId);

/// <summary>Why Discord refused a request.</summary>
/// <param name="Code">Discord's number for the reason.</param>
/// <param name="Message">The reason.</param>
/// <param name="Errors">What's wrong with each part of the message.</param>
/// <param name="RetryAfter">How many seconds to wait, after too many requests.</param>
internal sealed record DiscordError(int? Code, string? Message, JsonElement? Errors, double? RetryAfter);
