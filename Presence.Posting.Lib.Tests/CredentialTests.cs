using Presence.Posting.Lib.Connections.AT;
using Presence.Posting.Lib.Constants;

namespace Presence.Posting.Lib.Tests;

[TestClass]
[TestCategory("Unit")]
public class CredentialTests
{
    [TestMethod]
    public void ATAccount_Validates()
    {
        var account = new ATAccount("TEST", new Dictionary<NetworkCredentialType, string?>
        {
        });
        var (valid, errors) = account.Validate();
        Assert.IsFalse(valid);
        Assert.AreEqual(2, errors.Count());
        Assert.IsTrue(errors.Contains("Missing credential: TEST_AT_AccountName"));
        Assert.IsTrue(errors.Contains("Missing credential: TEST_AT_AppPassword"));

        account[NetworkCredentialType.AccountName] = "test";
        (valid, errors) = account.Validate();
        Assert.IsFalse(valid);
        Assert.AreEqual(1, errors.Count());
        Assert.IsTrue(errors.Contains("Missing credential: TEST_AT_AppPassword"));

        account[NetworkCredentialType.AppPassword] = " ";
        Assert.IsFalse(account.Validate().Item1, "A blank credential should count as missing");

        account[NetworkCredentialType.AppPassword] = "test";
        (valid, errors) = account.Validate();
        Assert.IsTrue(valid);
        Assert.AreEqual(0, errors.Count());
    }
}