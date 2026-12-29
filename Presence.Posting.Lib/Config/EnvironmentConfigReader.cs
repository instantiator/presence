using System.Collections;
using Presence.Posting.Lib.Constants;
using Presence.Posting.Lib.Helpers;
using Presence.SocialFormat.Lib.Networks;

namespace Presence.Posting.Lib.Config;

/// <summary>
/// The credentials for each account, by account prefix and then by network.
///
/// They are read from settings named <c>prefix_network_credential</c>, ignoring case, eg. <c>TEST1_AT_AccountName</c>.
/// </summary>
internal sealed class EnvironmentConfigReader : Dictionary<string, Dictionary<SocialNetwork, Dictionary<NetworkCredentialType, string?>>>
{
    /// <param name="env">
    /// The settings. If they include <see cref="ConfigKeys.JsonDataEnvKey"/>, its JSON is used in place of all the others.
    /// </param>
    /// <exception cref="ArgumentException">The settings are incomplete, or contradict each other.</exception>
    public EnvironmentConfigReader(IDictionary env)
    {
        var settings = JsonConfigReader.ReadJsonConfig(env[ConfigKeys.JsonDataEnvKey] as string) ?? env.ToStringDictionary();

        foreach (var prefix in ReadPrefixes(settings))
        {
            this[prefix] = ReadAccount(prefix, settings);
        }
    }

    /// <summary>
    /// Lists the prefix of each account to use.
    /// </summary>
    private static string[] ReadPrefixes(IDictionary<string, string?> settings)
    {
        settings.TryGetValue(ConfigKeys.AccountsEnvKey, out var accounts);
        var prefixes = (accounts ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        if (prefixes.Length == 0)
        {
            throw new ArgumentException($"Please provide a comma separated list of account prefixes in config key: {ConfigKeys.AccountsEnvKey}");
        }

        var repeated = prefixes.CountBy(prefix => prefix, StringComparer.OrdinalIgnoreCase).FirstOrDefault(count => count.Value > 1).Key;
        return repeated == null
            ? prefixes
            : throw new ArgumentException($"{ConfigKeys.AccountsEnvKey} lists an account more than once: {repeated}. Give each account a different prefix.");
    }

    /// <summary>
    /// Reads an account's credentials for each network it uses.
    /// </summary>
    private static Dictionary<SocialNetwork, Dictionary<NetworkCredentialType, string?>> ReadAccount(string prefix, IDictionary<string, string?> settings)
    {
        var account = Enum.GetValues<SocialNetwork>()
            .ToDictionary(network => network, network => ReadCredentials($"{prefix}_{network}_", settings))
            .Where(network => network.Value.Count > 0)
            .ToDictionary();

        return account.Count > 0
            ? account
            : throw new ArgumentException(
                $"No credentials found for account: {prefix}. Check its spelling in {ConfigKeys.AccountsEnvKey}, "
                + $"and that its settings are named {prefix}_<network>_<credential>, where the network is one of: {string.Join(", ", Enum.GetNames<SocialNetwork>())}");
    }

    /// <summary>
    /// Reads the credentials from the settings whose names begin with <paramref name="start"/>.
    ///
    /// NB. Errors name the setting, but never give its value, as it may be secret.
    /// </summary>
    private static Dictionary<NetworkCredentialType, string?> ReadCredentials(string start, IDictionary<string, string?> settings)
    {
        var credentials = new Dictionary<NetworkCredentialType, string?>();
        foreach (var (name, value) in settings.Select(setting => (setting.Key.Trim(), setting.Value?.Trim())))
        {
            if (!name.StartsWith(start, StringComparison.OrdinalIgnoreCase)) { continue; }
            if (!Enum.TryParse<NetworkCredentialType>(name[start.Length..], ignoreCase: true, out var type))
            {
                throw new ArgumentException($"Credential not recognised: {name}. It should end with one of: {string.Join(", ", Enum.GetNames<NetworkCredentialType>())}");
            }
            if (!credentials.TryAdd(type, value))
            {
                throw new ArgumentException($"Credential given more than once, with different capital letters: {name}. Remove all but one.");
            }
        }
        return credentials;
    }
}
