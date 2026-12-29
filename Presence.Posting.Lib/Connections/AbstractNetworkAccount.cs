using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Networks;

namespace Presence.Posting.Lib.Connections;

public abstract class AbstractNetworkAccount : Dictionary<NetworkCredentialType, string?>, INetworkAccount
{
    protected AbstractNetworkAccount(string accountPrefix, IDictionary<NetworkCredentialType, string?>? credentials = null)
    {
        AccountPrefix = accountPrefix;
        SetCredentials(credentials ?? new Dictionary<NetworkCredentialType, string?>());
    }

    public string AccountPrefix { get; init; }
    public abstract SocialNetwork SocialNetwork { get; }
    public abstract IEnumerable<NetworkCredentialType> AcceptedCredentials { get; }
    public abstract IEnumerable<NetworkCredentialType> RequiredCredentials { get; }

    /// <summary>
    /// Checks that the account has every credential it needs, and no others.
    /// </summary>
    /// <returns>Whether the account is valid, and a message about each problem.</returns>
    public (bool Valid, IEnumerable<string> Errors) Validate()
    {
        var unexpected = Keys.Except(AcceptedCredentials);
        var missing = RequiredCredentials.Where(type => string.IsNullOrWhiteSpace(this.GetValueOrDefault(type)));
        var errors = new List<string>();
        errors.AddRange(unexpected.Select(k => $"Unexpected credential: {SettingName(k)}"));
        errors.AddRange(missing.Select(k => $"Missing credential: {SettingName(k)}"));
        return (errors.Count == 0, errors);
    }

    /// <summary>
    /// The name of the setting that provides a credential for this account, eg. <c>TEST1_AT_AccountName</c>.
    /// </summary>
    private string SettingName(NetworkCredentialType type) => $"{AccountPrefix}_{SocialNetwork}_{type}";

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
                throw new ArgumentException($"Unexpected credential: {SettingName(key)}. {SocialNetwork} accounts accept: {string.Join(", ", AcceptedCredentials)}");
            }
        }
    }
}