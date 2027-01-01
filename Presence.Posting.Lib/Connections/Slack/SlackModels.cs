namespace Presence.Posting.Lib.Connections.Slack;

/// <summary>What begins every answer from Slack.</summary>
/// <param name="Ok">Whether it did what we asked.</param>
/// <param name="Error">If not, its name for the problem.</param>
internal record SlackResult(bool Ok, string? Error);

/// <summary>A message that was sent.</summary>
/// <param name="Ok">Whether it did what we asked.</param>
/// <param name="Error">If not, its name for the problem.</param>
/// <param name="Channel">The channel's ID, even if we gave its name.</param>
/// <param name="Ts">What Slack calls the message: the time it was sent.</param>
internal sealed record SlackPosted(bool Ok, string? Error, string Channel, string Ts) : SlackResult(Ok, Error);

/// <summary>Where to find a message on the web.</summary>
internal sealed record SlackPermalink(bool Ok, string? Error, string? Permalink) : SlackResult(Ok, Error);

/// <summary>Where to send a file. NB. Anyone who has the address can use it, so it mustn't appear in errors.</summary>
internal sealed record SlackUpload(bool Ok, string? Error, Uri UploadUrl, string FileId) : SlackResult(Ok, Error);
