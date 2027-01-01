using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Config;
using Presence.SocialFormat.Lib.Networks;

namespace Presence.Posting.Lib.Connections;

/// <summary>
/// The base for an account on a social network.
///
/// To support a network, extend this to say which credentials it needs. If the network needs a new kind, add it to <see cref="NetworkCredentialType"/> and <see cref="SettingTypes"/>.
/// </summary>
public abstract class AbstractNetworkAccount : Dictionary<NetworkCredentialType, string?>, INetworkAccount
{
    /// <summary>Creates an account.</summary>
    /// <param name="accountPrefix">Your own name for the account, eg. <c>TEST1</c>.</param>
    /// <param name="credentials">The credentials. Any that are missing can be added before you connect.</param>
    /// <exception cref="ArgumentException">There is a credential that the network doesn't use.</exception>
    protected AbstractNetworkAccount(string accountPrefix, IDictionary<NetworkCredentialType, string?>? credentials = null)
    {
        AccountPrefix = accountPrefix;
        SetCredentials(credentials ?? new Dictionary<NetworkCredentialType, string?>());
    }

    /// <inheritdoc/>
    public string AccountPrefix { get; init; }

    /// <inheritdoc/>
    public abstract SocialNetwork SocialNetwork { get; }

    /// <summary>Every credential and setting that the network can use, including those it requires.</summary>
    public virtual IEnumerable<NetworkCredentialType> AcceptedCredentials => SettingTypes.For(SocialNetwork).Select(type => Enum.Parse<NetworkCredentialType>(type.Name));

    /// <summary>The credentials that the network can't do without.</summary>
    public abstract IEnumerable<NetworkCredentialType> RequiredCredentials { get; }

    /// <inheritdoc/>
    public (bool Valid, IEnumerable<string> Errors) Validate()
    {
        var unexpected = Keys.Except(AcceptedCredentials);
        var missing = RequiredCredentials.Where(type => string.IsNullOrWhiteSpace(this.GetValueOrDefault(type)));
        var errors = new List<string>();
        errors.AddRange(unexpected.Select(k => $"Unexpected credential: {SettingName(k)}"));
        errors.AddRange(missing.Select(k => $"Missing credential: {SettingName(k)}"));
        errors.AddRange(this.Select(FindProblem).OfType<string>());
        return (errors.Count == 0, errors);
    }

    /// <summary>
    /// The name of the setting that provides a credential for this account, eg. <c>TEST1_AT_AccountName</c>.
    /// </summary>
    private string SettingName(NetworkCredentialType type) => $"{AccountPrefix}_{SocialNetwork}_{type}";

    /// <summary>Describes what's wrong with the value of a setting, or returns null if nothing is.</summary>
    private string? FindProblem(KeyValuePair<NetworkCredentialType, string?> setting)
        => SettingTypes.Find(SocialNetwork, $"{setting.Key}")?.FindProblem(SocialNetwork, setting.Value) is { } problem
            ? $"{SettingName(setting.Key)} isn't valid. {problem}"
            : null;

    private void SetCredentials(IDictionary<NetworkCredentialType, string?> credentials)
    {
        foreach (var (key, value) in credentials)
        {
            if (AcceptedCredentials.Contains(key))
            {
                this[key] = value;
            }
            else
            {
                throw new ArgumentException(SettingTypes.NotRecognised(SettingName(key), SocialNetwork));
            }
        }
    }
}