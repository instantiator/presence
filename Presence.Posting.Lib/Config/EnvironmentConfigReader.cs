using System.Collections;
using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Config;
using Presence.SocialFormat.Lib.Networks;

namespace Presence.Posting.Lib.Config;

/// <summary>
/// The credentials and settings for each account, by account prefix and then by network.
///
/// They are read from settings named <c>prefix_network_credential</c>, ignoring case, eg. <c>TEST1_AT_AccountName</c>.
/// </summary>
internal sealed class EnvironmentConfigReader : Dictionary<string, Dictionary<SocialNetwork, Dictionary<NetworkCredentialType, string?>>>
{
    /// <param name="env">The settings. They override any in the JSON of <see cref="ConfigKeys.JsonDataEnvKey"/>.</param>
    /// <exception cref="ArgumentException">The settings are incomplete, or contradict each other.</exception>
    public EnvironmentConfigReader(IDictionary env) : this(env, out var problems)
    {
        if (problems.Count > 0) { throw new ArgumentException(string.Join('\n', problems)); }
    }

    /// <summary>Reads every account that it can.</summary>
    /// <param name="env">The settings.</param>
    /// <param name="problems">What's wrong with each account that's left out.</param>
    /// <exception cref="ArgumentException">There are no accounts, or one is listed twice.</exception>
    public EnvironmentConfigReader(IDictionary env, out List<string> problems)
    {
        problems = [];
        var settings = new AccountSettings(env).All;

        foreach (var prefix in ReadPrefixes(settings))
        {
            try
            {
                this[prefix] = ReadAccount(prefix, settings);
            }
            catch (ArgumentException e)
            {
                problems.Add(e.Message);
            }
        }
    }

    /// <summary>
    /// Lists the prefix of each account to use.
    /// </summary>
    private static string[] ReadPrefixes(Dictionary<string, string?> settings)
    {
        var prefixes = (settings[ConfigKeys.AccountsEnvKey] ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (prefixes.Length == 0)
        {
            throw new ArgumentException($"There are no accounts. List their names in {ConfigKeys.AccountsEnvKey}, separated by commas, or give them as JSON.");
        }

        var repeated = prefixes.CountBy(prefix => prefix, StringComparer.OrdinalIgnoreCase).FirstOrDefault(count => count.Value > 1).Key;
        return repeated == null
            ? prefixes
            : throw new ArgumentException($"{ConfigKeys.AccountsEnvKey} lists an account more than once: {repeated}. Give each account a different prefix.");
    }

    /// <summary>
    /// Reads an account's credentials for each network it uses.
    /// </summary>
    private static Dictionary<SocialNetwork, Dictionary<NetworkCredentialType, string?>> ReadAccount(string prefix, Dictionary<string, string?> settings)
    {
        var account = Enum.GetValues<SocialNetwork>()
            .ToDictionary(network => network, network => ReadCredentials(prefix, network, settings))
            .Where(network => network.Value.Count > 0)
            .ToDictionary();

        return account.Count > 0
            ? account
            : throw new ArgumentException(
                $"No credentials found for account: {prefix}. Check its spelling in {ConfigKeys.AccountsEnvKey}, "
                + $"and that its settings are named {prefix}_<network>_<credential>, where the network is one of: {string.Join(", ", Enum.GetNames<SocialNetwork>())}");
    }

    /// <summary>
    /// Reads an account's credentials and settings for one network.
    ///
    /// NB. Errors name the setting, but never give its value, as it may be secret.
    /// </summary>
    private static Dictionary<NetworkCredentialType, string?> ReadCredentials(string prefix, SocialNetwork network, Dictionary<string, string?> settings)
    {
        var start = $"{prefix}_{network}_";
        var credentials = new Dictionary<NetworkCredentialType, string?>();
        foreach (var (name, value) in settings.Select(setting => (setting.Key.Trim(), setting.Value?.Trim())))
        {
            if (!name.StartsWith(start, StringComparison.OrdinalIgnoreCase)) { continue; }
            var type = SettingTypes.Find(network, name[start.Length..]) ?? throw new ArgumentException(SettingTypes.NotRecognised(name, network));
            if (!credentials.TryAdd(Enum.Parse<NetworkCredentialType>(type.Name), value))
            {
                throw new ArgumentException($"Setting given more than once, with different capital letters: {name}. Remove all but one.");
            }
        }
        return credentials;
    }
}
