namespace Presence.Posting.Lib.Connections.Slack;

/// <summary>Slack understood a request, but refused it.</summary>
internal sealed class SlackException : HttpRequestException
{
    /// <param name="code">Slack's name for the problem, eg. <c>not_in_channel</c>.</param>
    public SlackException(string code) : base(Explain(code))
    {
        Code = code;
    }

    /// <summary>Slack's name for the problem.</summary>
    public string Code { get; }

    /// <summary>Whether the app's token is the problem.</summary>
    public bool RefusedToken => IsAboutToken(Code);

    /// <summary>Whether Slack may have done some of what we asked. It says so of the first two, and the last is ours, for an answer without a reason.</summary>
    public bool MayHaveWorked => Code is "fatal_error" or "internal_error" or "unknown_error";

    /// <summary>Whether Slack refused to store an image, or the workspace doesn't allow it.</summary>
    public bool RefusedImage => Code is "file_type_not_allowed" or "blocked_file_type" or "file_upload_size_restricted"
        or "file_upload_quota_exceeded" or "file_uploads_disabled" or "storage_limit_reached";

    /// <summary>Whether Slack refused a message because of the images in it. The second is an administrator's choice, for channels shared with other workspaces.</summary>
    public bool RefusedPostForImages => Code is "invalid_blocks" or "slack_connect_file_link_sharing_blocked";

    private static bool IsAboutToken(string code) => code is "invalid_auth" or "not_authed" or "account_inactive" or "token_revoked" or "token_expired";

    private static string Explain(string code) => code switch
    {
        _ when IsAboutToken(code) => $"Slack refused the token ({code}). Copy the Bot User OAuth Token from your Slack app again.",
        "not_in_channel" => $"The Slack app isn't in the channel ({code}). Invite the app to it. To post in public channels without an invitation, the app needs chat:write.public: reinstall it after adding that.",
        "channel_not_found" => $"Slack can't post to the channel ({code}). Check its name. If it's private, invite the app to it, and use its ID.",
        "missing_scope" => $"The Slack app needs another permission ({code}). It needs chat:write, chat:write.public and files:write. Reinstall it after adding them.",
        "invalid_blocks" => $"Slack couldn't show this post's images ({code}).",
        _ => $"Slack refused: {code}"
    };
}
