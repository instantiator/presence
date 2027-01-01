using System.Collections;
using Presence.SocialFormat.Lib.Networks;

namespace Presence.SocialFormat.Lib.Config;

/// <summary>
/// The settings for every account, combined from each place that they can be given.
///
/// Each of these overrides those before it, one setting at a time:
/// 1. JSON: the <c>PRESENCE_CONFIG_JSON</c> variable, then files, then text
/// 2. an <c>.env</c> file
/// 3. variables
/// 4. settings that came with a formatted thread
/// 5. single values
///
/// A blank never overrides anything. A null does: it clears the setting, as if nothing before it had given it.
/// </summary>
public sealed class AccountSettings
{
    /// <summary>The name of the variable that can hold settings as JSON.</summary>
    public const string JsonName = "PRESENCE_CONFIG_JSON";

    /// <summary>The name of the setting that lists the accounts to use, separated by commas.</summary>
    public const string AccountsName = "PRESENCE_ACCOUNTS";

    private readonly Dictionary<string, string?> parameters;
    private readonly List<string> accountsInJson;

    /// <summary>Reads and combines settings. In each list, later ones win.</summary>
    /// <param name="variables">Variables, usually from <see cref="Environment.GetEnvironmentVariables()"/>.</param>
    /// <param name="envFile">The variables from an <c>.env</c> file.</param>
    /// <param name="jsonPaths">The paths of JSON files.</param>
    /// <param name="jsonTexts">JSON.</param>
    /// <param name="jsonParameters">Single values, eg. <c>$.NEWS.Mastodon.MaxLength: 500</c>.</param>
    /// <exception cref="FileNotFoundException">A JSON file doesn't exist.</exception>
    /// <exception cref="System.Text.Json.JsonException">Some JSON isn't valid.</exception>
    /// <exception cref="ArgumentException">Some JSON has a setting that isn't recognised or valid, or is given twice.</exception>
    public AccountSettings(IDictionary variables, IDictionary? envFile = null, IEnumerable<string>? jsonPaths = null, IEnumerable<string>? jsonTexts = null, IEnumerable<string>? jsonParameters = null)
    {
        var fromVariables = Combine(ToSettings(envFile ?? new Hashtable()), ToSettings(variables));
        fromVariables.Remove(JsonName, out var jsonVariable);
        var fromJson = Combine([
            JsonSettings.Read(jsonVariable, JsonName),
            .. (jsonPaths ?? []).Select(ReadFile),
            .. (jsonTexts ?? []).Select(json => JsonSettings.Read(json, "--json-config"))]);
        parameters = Combine((jsonParameters ?? []).Select(JsonSettings.ReadParameter));

        All = Combine(fromJson, fromVariables, parameters);
        accountsInJson = Distinct(fromJson.Keys.Concat(parameters.Keys).Select(name => SettingName.Parse(name)?.Account).OfType<string>());
        var accounts = Accounts.Count > 0 ? Find(AccountsName) : accountsInJson.Count > 0 ? string.Join(',', accountsInJson) : null;
        All = Combine(All, new() { [AccountsName] = accounts });
    }

    /// <summary>
    /// Every setting by its long name, eg. <c>NEWS_Mastodon_MaxLength</c>, along with any other variables.
    ///
    /// NB. This includes credentials. If there is JSON and <c>PRESENCE_ACCOUNTS</c> wasn't given, it lists every account in the JSON.
    /// </summary>
    public Dictionary<string, string?> All { get; private set; }

    /// <summary>The accounts to use.</summary>
    public IReadOnlyList<string> Accounts
        => Distinct((Find(AccountsName) ?? string.Empty).Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries));

    /// <summary>The accounts that are in the JSON, but won't be used as <c>PRESENCE_ACCOUNTS</c> doesn't list them.</summary>
    public IReadOnlyList<string> UnusedAccounts => accountsInJson.Except(Accounts, StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>
    /// Adds the settings that came with a formatted thread. They override all but single values.
    ///
    /// Those for an account or network that has no settings here are ignored, as nothing will be posted to it. So are those that
    /// only affect formatting, as that's done. What was given here is kept, to compare with what the thread was formatted with.
    /// </summary>
    /// <exception cref="ArgumentException">There's a credential, or a setting that isn't recognised or valid.</exception>
    public void AddFromThread(IReadOnlyDictionary<string, string>? settings)
    {
        foreach (var (name, value) in settings ?? new Dictionary<string, string>())
        {
            // NB. a thread that could set the server, for example, could have the account's token sent to it
            var parts = SettingName.Parse(name);
            if (parts == null || SettingTypes.Find(parts.Network, parts.Setting) is not { IsCredential: false } type)
            {
                throw new ArgumentException($"The formatted thread has a setting that it can't: {name}. Format it again.");
            }
            if (type.FindProblem(parts.Network, value) is { } problem) { throw new ArgumentException($"{name} isn't valid. {problem}"); }
            if (type.IsForFormatting) { continue; }

            var start = SettingName.Start(parts.Account, parts.Network);
            if (All.Keys.Any(known => known.StartsWith(start, StringComparison.OrdinalIgnoreCase)))
            {
                All = Combine(All, new() { [name] = value }, parameters);
            }
        }
    }

    /// <summary>An account's settings on a network, by their short names, eg. <c>MaxLength</c>. Credentials and blank settings are left out.</summary>
    /// <exception cref="ArgumentException">One isn't valid.</exception>
    public Dictionary<string, string> ForThread(string account, SocialNetwork network)
    {
        var found = new Dictionary<string, string>();
        foreach (var type in SettingTypes.For(network).Where(type => !type.IsCredential))
        {
            var name = SettingName.Start(account, network) + type.Name;
            var value = Find(name);
            if (type.FindProblem(network, value) is { } problem) { throw new ArgumentException($"{name} isn't valid. {problem}"); }
            if (!string.IsNullOrWhiteSpace(value)) { found[type.Name] = value.Trim(); }
        }
        return found;
    }

    /// <summary>Describes each setting of the <see cref="Accounts"/> that isn't recognised or valid. NB. This never shows a value, as it may be secret.</summary>
    public IReadOnlyList<string> FindProblems()
    {
        var problems = new List<string>();
        foreach (var (name, parts, value) in FindUsed())
        {
            if (SettingTypes.Find(parts.Network, parts.Setting) is not { } type) { problems.Add(SettingTypes.NotRecognised(name, parts.Network)); }
            else if (type.FindProblem(parts.Network, value) is { } problem) { problems.Add($"{name} isn't valid. {problem}"); }
        }
        return problems;
    }

    /// <summary>Describes each credential of the <see cref="Accounts"/> that's still a placeholder from an example, eg. <c>&lt;your access token&gt;</c>.</summary>
    public IReadOnlyList<string> FindPlaceholders()
        => FindUsed()
            .Where(setting => SettingTypes.Find(setting.Parts.Network, setting.Parts.Setting) is { IsCredential: true })
            .Where(setting => setting.Value?.Trim() is ['<', .., '>'])
            .Select(setting => $"{setting.Name} is still a placeholder. Replace all of it, including the < and >.")
            .ToList();

    /// <summary>The settings of the <see cref="Accounts"/>, without any other variables.</summary>
    private IEnumerable<(string Name, SettingName Parts, string? Value)> FindUsed()
    {
        foreach (var (name, value) in All)
        {
            if (SettingName.Parse(name.Trim()) is { } parts && Accounts.Contains(parts.Account, StringComparer.OrdinalIgnoreCase)) { yield return (name, parts, value); }
        }
    }

    private string? Find(string name) => All.LastOrDefault(setting => setting.Key.Trim().Equals(name, StringComparison.OrdinalIgnoreCase)).Value;

    private static List<string> Distinct(IEnumerable<string> accounts) => accounts.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    private static Dictionary<string, string?> ToSettings(IDictionary variables)
        => variables.Keys.Cast<string>().ToDictionary(name => name, name => (string?)variables[name]);

    private static Dictionary<string, string?> ReadFile(string path)
        => File.Exists(path)
            ? JsonSettings.Read(File.ReadAllText(path), path)
            // It may hold credentials, so don't repeat it
            : path.Contains('{') ? throw new ArgumentException("--json-path needs the path of a file, but it was given JSON. Put that in a file, or use --json-config if it has no credentials.")
            : throw new FileNotFoundException($"Configuration file not found: {path}", path);

    /// <summary>
    /// Combines settings. Later sources win, whatever the case of the names.
    ///
    /// A blank is only kept if nothing before it has the name, so that an error can still say that a credential is missing.
    ///
    /// NB. If one source gives a name twice, in different cases, both are kept. That's only a mistake if an account uses it.
    /// </summary>
    private static Dictionary<string, string?> Combine(params IEnumerable<Dictionary<string, string?>> sources)
        => sources.Aggregate(new Dictionary<string, string?>(), (combined, source) =>
        {
            var known = combined.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
            var given = source.Where(setting => setting.Value == null || !string.IsNullOrWhiteSpace(setting.Value) || !known.Contains(setting.Key)).ToDictionary();
            var overridden = given.Keys.ToHashSet(StringComparer.OrdinalIgnoreCase);
            return combined.Where(setting => !overridden.Contains(setting.Key)).Concat(given).ToDictionary();
        });
}
