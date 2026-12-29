namespace Presence.Posting.Lib.Constants;

/// <summary>The names of settings that aren't for one particular account.</summary>
public static class ConfigKeys
{
    /// <summary>All of the settings, as a JSON object with a text value for each name. If this is given, no others are used.</summary>
    public const string JsonDataEnvKey = "PRESENCE_CONFIG_JSON";

    /// <summary>The prefix of each account to use, separated by commas, eg. <c>TEST1,TEST2</c>.</summary>
    public const string AccountsEnvKey = "PRESENCE_ACCOUNTS";
}