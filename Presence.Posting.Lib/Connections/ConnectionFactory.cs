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
/// Creates the <see cref="INetworkConnection"/> for an account on a social network.
///
/// Connections are found by reflection, so this doesn't need to change when a network is added.
/// Each connection class needs one public constructor, which accepts its own type of account.
/// </summary>
public class ConnectionFactory
{
    private static readonly FrozenDictionary<SocialNetwork, NetworkTypes> Networks = typeof(ConnectionFactory).Assembly
        .GetTypes()
        .Where(type => type.IsAssignableTo(typeof(INetworkConnection)) && !type.IsAbstract)
        .Select(connectionType => new NetworkTypes(AccountTypeFor(connectionType), connectionType))
        .ToFrozenDictionary(types => NetworkOf(types.Account));

    /// <summary>
    /// The social networks that can be connected to.
    /// </summary>
    public static IReadOnlyCollection<SocialNetwork> SupportedNetworks => Networks.Keys;

    /// <summary>
    /// Creates a connection for every account in the settings. None are connected yet.
    /// </summary>
    /// <param name="env">Settings, as described by <see cref="EnvironmentConfigReader"/>.</param>
    /// <exception cref="ArgumentException">An account isn't set up correctly.</exception>
    public static IReadOnlyList<INetworkConnection> CreateConnections(IDictionary env)
        => new EnvironmentConfigReader(env)
            .SelectMany(account => account.Value.Select(network => CreateConnection(account.Key, network.Key, network.Value)))
            .ToList();

    /// <summary>
    /// Creates a connection for one account. It isn't connected yet.
    /// </summary>
    /// <exception cref="NotSupportedException">There is no connection for the network.</exception>
    /// <exception cref="ArgumentException">A credential is missing, or doesn't belong to the network.</exception>
    public static INetworkConnection CreateConnection(string prefix, SocialNetwork network, IDictionary<NetworkCredentialType, string?> credentials)
    {
        if (!Networks.TryGetValue(network, out var types))
        {
            throw new NotSupportedException($"Network {network} is not supported.");
        }

        var account = Create<INetworkAccount>(types.Account, prefix, credentials);
        var (valid, errors) = account.Validate();
        if (!valid) { throw new ArgumentException(string.Join(", ", errors)); }

        return Create<INetworkConnection>(types.Connection, account);
    }

    public static ConsoleConnection CreateConsole(string prefix, IDictionary<NetworkCredentialType, string?> credentials)
        => new ConsoleConnection(new ConsoleAccount(prefix, credentials));

    public static ATConnection CreateAT(string prefix, IDictionary<NetworkCredentialType, string?> credentials)
        => new ATConnection(new ATAccount(prefix, credentials));

    public static SlackWebhookConnection CreateSlackWebhook(string prefix, IDictionary<NetworkCredentialType, string?> credentials)
        => new SlackWebhookConnection(new SlackWebhookAccount(prefix, credentials));

    /// <summary>
    /// The type of account that a connection's constructor accepts.
    /// </summary>
    private static Type AccountTypeFor(Type connectionType)
        => connectionType.GetConstructors().Single().GetParameters().Single().ParameterType;

    /// <summary>
    /// The network that a type of account belongs to. Only an instance can say, so this creates an empty one.
    /// </summary>
    private static SocialNetwork NetworkOf(Type accountType)
        => Create<INetworkAccount>(accountType, string.Empty, new Dictionary<NetworkCredentialType, string?>()).SocialNetwork;

    /// <summary>
    /// Calls a type's only public constructor. Errors it throws reach the caller unchanged.
    /// </summary>
    private static T Create<T>(Type type, params object[] arguments)
        => (T)type.GetConstructors().Single().Invoke(BindingFlags.DoNotWrapExceptions, null, arguments, null);

    /// <summary>
    /// The types that represent an account on a network, and a connection to it.
    /// </summary>
    private sealed record NetworkTypes(Type Account, Type Connection);
}
