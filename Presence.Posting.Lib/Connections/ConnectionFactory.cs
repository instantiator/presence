using System.Collections;
using System.Collections.Frozen;
using System.Reflection;
using Presence.Posting.Lib.Config;
using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Networks;

namespace Presence.Posting.Lib.Connections;

/// <summary>
/// Creates the <see cref="INetworkConnection"/> for an account on a social network. Start here.
///
/// Connections are found by reflection, so this doesn't need to change when a network is added.
/// Each connection class needs one public constructor, which accepts its own type of account.
/// </summary>
/// <example>
/// <code>
/// // response is from ThreadBuilder.Build, with a thread for each network
/// foreach (var connection in ConnectionFactory.CreateConnections(Environment.GetEnvironmentVariables()))
/// {
///     await using (connection)
///     {
///         await connection.ConnectAsync();
///         await connection.PostAsync(response.Threads[connection.Network].Posts);
///     }
/// }
/// </code>
/// </example>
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
    /// <param name="env">
    /// The settings, usually from <see cref="Environment.GetEnvironmentVariables()"/>. <c>PRESENCE_ACCOUNTS</c> lists the prefix of
    /// each account, eg. <c>TEST1,TEST2</c>. Each credential is named <c>prefix_network_credential</c>, eg. <c>TEST1_AT_AccountName</c>.
    /// See <see cref="SocialNetwork"/> and <see cref="NetworkCredentialType"/> for the names, which can be in any case.
    /// They can also be given as JSON, in <c>PRESENCE_CONFIG_JSON</c>. Any given by name override those.
    /// </param>
    /// <exception cref="ArgumentException">No accounts are listed, or some aren't set up correctly. The message has a line for each problem.</exception>
    /// <exception cref="System.Text.Json.JsonException">The JSON isn't valid.</exception>
    public static IReadOnlyList<INetworkConnection> CreateConnections(IDictionary env)
    {
        var accounts = new EnvironmentConfigReader(env, out var problems);
        var connections = new List<INetworkConnection>();
        foreach (var (prefix, networks) in accounts)
        {
            foreach (var (network, credentials) in networks)
            {
                try
                {
                    connections.Add(CreateConnection(prefix, network, credentials));
                }
                catch (ArgumentException e)
                {
                    problems.Add(e.Message);
                }
            }
        }
        return problems.Count == 0 ? connections : throw new ArgumentException(string.Join('\n', problems));
    }

    /// <summary>
    /// Creates a connection for one account. It isn't connected yet.
    /// </summary>
    /// <param name="prefix">Your own name for the account, to tell it apart from others.</param>
    /// <param name="network">The network that the account is on.</param>
    /// <param name="credentials">What the network needs to connect, eg. an account name and app password for <see cref="SocialNetwork.AT"/>.</param>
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
        if (!valid) { throw new ArgumentException(string.Join('\n', errors)); }

        return Create<INetworkConnection>(types.Connection, account);
    }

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
