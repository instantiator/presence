using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Connections.Console;

/// <summary>Prints posts to the console, as standard error, for testing.</summary>
public class ConsoleConnection : AbstractNetworkConnection
{
    /// <summary>Creates a connection. It doesn't connect until you ask it to.</summary>
    public ConsoleConnection(ConsoleAccount account) : base(account)
    {
    }

    private bool connected;

    /// <inheritdoc/>
    public override bool Connected => connected;

    /// <inheritdoc/>
    public override async Task<INetworkPostReference> PostAsync(CommonPost post, INetworkPostReference? replyTo = default, CancellationToken cancellationToken = default)
    {
        var key = Guid.NewGuid().ToString();
        System.Console.Error.WriteLine($"{Account[NetworkCredentialType.PrintPrefix]} ({key}): {(replyTo != null ? $"(reply to: {replyTo.NetworkReferences["guid"]}) " : "")}{post.ComposeText()}");
        return new ConsolePostReference
        {
            NetworkReferences = new Dictionary<string, string?>()
            {
                { "guid", key }
            },
            Origin = post
        };
    }

    /// <inheritdoc/>
    public override async Task<bool> DeletePostAsync(INetworkPostReference reference, CancellationToken cancellationToken = default)
    {
        System.Console.Error.WriteLine($"{Account[NetworkCredentialType.PrintPrefix]} Deletion ({reference.NetworkReferences["guid"]})");
        return true;
    }

    /// <inheritdoc/>
    protected override async Task<bool> ConnectImplementationAsync(INetworkAccount account, CancellationToken cancellationToken)
    {
        connected = true;
        System.Console.Error.WriteLine($"{Account[NetworkCredentialType.PrintPrefix]} Connected: {account.AccountPrefix}");
        return Connected;
    }

    /// <inheritdoc/>
    protected override async Task DisconnectImplementationAsync()
    {
        connected = false;
        System.Console.Error.WriteLine($"{Account[NetworkCredentialType.PrintPrefix]} Disconnect");
    }

}