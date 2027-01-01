using Presence.SocialFormat.Lib.Config;

namespace Presence.Posting.Lib.Constants;

/// <summary>The names of settings that aren't for one particular account.</summary>
public static class ConfigKeys
{
    /// <summary>Settings as JSON. Any variables that are also given override them.</summary>
    public const string JsonDataEnvKey = AccountSettings.JsonName;

    /// <summary>The prefix of each account to use, separated by commas, eg. <c>TEST1,TEST2</c>. Without it, every account in the JSON is used.</summary>
    public const string AccountsEnvKey = AccountSettings.AccountsName;
}