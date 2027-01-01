using Presence.Posting.Lib.Connections;
using Presence.Posting.Lib.Connections.Mastodon;
using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Tests;

/// <summary>Tests how a connection reads its account's settings.</summary>
[TestClass]
[TestCategory("Unit")]
public class SettingTests
{
    [TestMethod]
    [DataRow(NetworkCredentialType.Visibility, " Quiet-Public ", "quiet-public", DisplayName = "It has a list of values, so capitals don't matter")]
    [DataRow(NetworkCredentialType.Server, " Mastodon.Example ", "Mastodon.Example", DisplayName = "It has no list, so capitals are kept")]
    [DataRow(NetworkCredentialType.Visibility, " ", null, DisplayName = "Blank")]
    [DataRow(NetworkCredentialType.Visibility, null, null, DisplayName = "Not given")]
    public void Setting_OnlyLosesCapitals_IfItHasAListOfValues(NetworkCredentialType type, string? written, string? expected)
    {
        var account = new MastodonAccount("TEST", new Dictionary<NetworkCredentialType, string?> { [type] = written });

        Assert.AreEqual(expected, new SettingReader(account).Read(type));
    }

    /// <summary>
    /// Gives tests the use of <see cref="AbstractNetworkConnection.Setting"/>. It can't connect.
    ///
    /// No connection reads a setting without a list of values this way yet, so they can't show that its capitals are kept.
    /// </summary>
    private sealed class SettingReader(INetworkAccount account) : AbstractNetworkConnection(account)
    {
        public string? Read(NetworkCredentialType type) => Setting(type);

        public override bool Connected => false;

        protected override Task<bool> ConnectImplementationAsync(INetworkAccount account, CancellationToken cancellationToken) => throw new NotSupportedException();

        protected override Task DisconnectImplementationAsync() => Task.CompletedTask;

        public override Task<INetworkPostReference> PostAsync(CommonPost post, INetworkPostReference? replyTo = default, CancellationToken cancellationToken = default) => throw new NotSupportedException();

        public override Task<bool> DeletePostAsync(INetworkPostReference reference, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    }
}
