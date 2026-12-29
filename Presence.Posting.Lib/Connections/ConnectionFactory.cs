using System.Collections;
using System.Collections.Frozen;
using System.Reflection;
using Presence.Posting.Lib.Config;
using Presence.Posting.Lib.Connections.AT;
using Presence.Posting.Lib.Connections.Console;
using Presence.Posting.Lib.Connections.Slack;
using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Networks;

namespace Presence.Posting.Lib.Connections;

/// <summary>
/// Discovers and creates <see cref="INetworkConnection"/> instances for supported social networks.
/// </summary>
public class ConnectionFactory
{
    private static readonly FrozenDictionary<SocialNetwork, Func<string, IDictionary<NetworkCredentialType, string?>, INetworkConnection>> Connections = DiscoverConnections();

    /// <summary>
    /// Social networks with discovered <see cref="INetworkAccount"/> and <see cref="INetworkConnection"/> implementations.
    /// </summary>
    public static IReadOnlyCollection<SocialNetwork> SupportedNetworks => Connections.Keys;

    public static IEnumerable<INetworkConnection> CreateConnections(IDictionary env)
    {
        var environment = new EnvironmentConfigReader(env);
        return environment.Keys.SelectMany((prefix) => environment[prefix].Keys.Select((network) => CreateConnection(prefix, network, environment[prefix][network])));
    }

    public static INetworkConnection CreateConnection(string prefix, SocialNetwork network, IDictionary<NetworkCredentialType, string?> credentials)
        => Connections.TryGetValue(network, out var create)
            ? create(prefix, credentials)
            : throw new NotSupportedException($"Network {network} is not supported.");

    public static ConsoleConnection CreateConsole(string prefix, IDictionary<NetworkCredentialType, string?> credentials)
        => new ConsoleConnection(new ConsoleAccount(prefix, credentials));

    public static ATConnection CreateAT(string prefix, IDictionary<NetworkCredentialType, string?> credentials)
        => new ATConnection(new ATAccount(prefix, credentials));

    public static SlackWebhookConnection CreateSlackWebhook(string prefix, IDictionary<NetworkCredentialType, string?> credentials)
        => new SlackWebhookConnection(new SlackWebhookAccount(prefix, credentials));

    private static FrozenDictionary<SocialNetwork, Func<string, IDictionary<NetworkCredentialType, string?>, INetworkConnection>> DiscoverConnections()
    {
        var assemblyTypes = typeof(ConnectionFactory).Assembly.GetTypes();
        var emptyCredentials = new Dictionary<NetworkCredentialType, string?>();

        var connectionConstructors = assemblyTypes
            .Where(t => !t.IsAbstract && !t.IsInterface && typeof(INetworkConnection).IsAssignableFrom(t))
            .SelectMany(t => t.GetConstructors(BindingFlags.Public | BindingFlags.Instance)
                .Where(c => c.GetParameters().Length == 1 && typeof(INetworkAccount).IsAssignableFrom(c.GetParameters()[0].ParameterType)))
            .ToList();

        var factories = new Dictionary<SocialNetwork, Func<string, IDictionary<NetworkCredentialType, string?>, INetworkConnection>>();

        foreach (var accountType in assemblyTypes)
        {
            if (accountType.IsAbstract || accountType.IsInterface || !typeof(INetworkAccount).IsAssignableFrom(accountType))
            {
                continue;
            }

            var accountCtor = accountType
                .GetConstructors(BindingFlags.Public | BindingFlags.Instance)
                .FirstOrDefault(c =>
                {
                    var parameters = c.GetParameters();
                    return parameters.Length == 2
                        && parameters[0].ParameterType == typeof(string)
                        && parameters[1].ParameterType.IsAssignableFrom(typeof(Dictionary<NetworkCredentialType, string?>));
                });

            if (accountCtor is null)
            {
                continue;
            }

            var probeAccount = (INetworkAccount)accountCtor.Invoke([string.Empty, emptyCredentials]);
            var network = probeAccount.SocialNetwork;

            var connectionCtor = connectionConstructors.FirstOrDefault(c => c.GetParameters()[0].ParameterType == accountType)
                ?? connectionConstructors.FirstOrDefault(c =>
                    c.GetParameters()[0].ParameterType.IsAssignableFrom(accountType)
                    && c.DeclaringType!.Name.StartsWith(network.ToString(), StringComparison.OrdinalIgnoreCase));

            if (connectionCtor is null)
            {
                continue;
            }

            factories[network] = (prefix, credentials) =>
            {
                // Let errors about bad credentials reach the user as they were thrown
                var account = (INetworkAccount)accountCtor.Invoke(BindingFlags.DoNotWrapExceptions, null, [prefix, credentials], null);
                return (INetworkConnection)connectionCtor.Invoke(BindingFlags.DoNotWrapExceptions, null, [account], null);
            };
        }

        return factories.ToFrozenDictionary();
    }
}