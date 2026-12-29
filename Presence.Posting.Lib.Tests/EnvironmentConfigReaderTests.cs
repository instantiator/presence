using System.Collections;
using System.Text.Json;
using Presence.Posting.Lib.Config;
using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Networks;

namespace Presence.Posting.Lib.Tests;

[TestClass]
public class EnvironmentConfigReaderTests
{

    [TestMethod]
    [TestCategory("Unit")]
    public void EnvironmentConfigReader_ExtractsIgnoringCase_MultipleAccounts()
    {
        var environments = new List<IDictionary>()
        {
            new Dictionary<string,string>()
            {
                { ConfigKeys.AccountsEnvKey, "TEST0,TEST1" },
                { "TEST0_CONSOLE_PRINTPREFIX", "printprefix:test0" },
                { "TEST1_AT_ACCOUNTNAME", "account:test1" },
                { "TEST1_AT_APPPASSWORD", "password:test1" }
            },
            new Dictionary<string,string>()
            {
                { ConfigKeys.AccountsEnvKey, "TEST0,TEST1" },
                { "TEST0_console_printprefix", "printprefix:test0" },
                { "TEST1_at_accountname", "account:test1" },
                { "TEST1_at_apppassword", "password:test1" }
            }
        };

        foreach (var env in environments)
        {
            var reader = new EnvironmentConfigReader(env);
            Assert.AreEqual(2, reader.Count);
            Assert.IsTrue(reader.ContainsKey("TEST0"));
            Assert.IsTrue(reader.ContainsKey("TEST1"));
            Assert.AreEqual("printprefix:test0", reader["TEST0"][SocialNetwork.Console][NetworkCredentialType.PrintPrefix]);
            Assert.AreEqual("account:test1", reader["TEST1"][SocialNetwork.AT][NetworkCredentialType.AccountName]);
            Assert.AreEqual("password:test1", reader["TEST1"][SocialNetwork.AT][NetworkCredentialType.AppPassword]);
        }
    }

    [TestMethod]
    [TestCategory("Unit")]
    public void EnvironmentConfigReader_ExtractsOnly_AccountsInTheAccountsVariable()
    {
        var env = new Dictionary<string, string>()
        {
            { ConfigKeys.AccountsEnvKey, "TEST0,TEST1" },
            { "TEST0_CONSOLE_PRINTPREFIX", "printprefix:test0" },
            { "TEST1_AT_ACCOUNTNAME", "account:test1" },
            { "TEST1_AT_APPPASSWORD", "password:test1" },
            { "TEST2_AT_ACCOUNTNAME", "account:test2" },
            { "TEST2_AT_APPPASSWORD", "password:test2" },
        };
        var reader = new EnvironmentConfigReader(env);
        Assert.AreEqual(2, reader.Count);
        Assert.IsTrue(reader.ContainsKey("TEST0"));
        Assert.IsTrue(reader.ContainsKey("TEST1"));
        Assert.IsFalse(reader.ContainsKey("TEST2"));
    }

    [TestMethod]
    [TestCategory("Unit")]
    public void EnvironmentConfigReader_CanExtract_JsonConfiguration()
    {
        var env = new Dictionary<string, string>()
        {
            { ConfigKeys.JsonDataEnvKey, @"
                {
                    ""PRESENCE_ACCOUNTS"": ""TEST0,TEST1"",
                    ""TEST0_CONSOLE_PRINTPREFIX"": ""printprefix:test0"",
                    ""TEST1_AT_ACCOUNTNAME"": ""account:test1"",
                    ""TEST1_AT_APPPASSWORD"": ""password:test1""
                }" }
        };
        var reader = new EnvironmentConfigReader(env);
        Assert.AreEqual(2, reader.Count, JsonSerializer.Serialize(reader));
        Assert.IsTrue(reader.ContainsKey("TEST0"));
        Assert.IsTrue(reader.ContainsKey("TEST1"));
        Assert.AreEqual("printprefix:test0", reader["TEST0"][SocialNetwork.Console][NetworkCredentialType.PrintPrefix]);
        Assert.AreEqual("account:test1", reader["TEST1"][SocialNetwork.AT][NetworkCredentialType.AccountName]);
        Assert.AreEqual("password:test1", reader["TEST1"][SocialNetwork.AT][NetworkCredentialType.AppPassword]);
    }

    [TestMethod]
    [TestCategory("Unit")]
    public void EnvironmentConfigReader_JsonConfiguration_Supersedes_OtherKeys()
    {
        var env = new Dictionary<string, string>()
        {
            {
                ConfigKeys.JsonDataEnvKey, @"
                {
                    ""PRESENCE_ACCOUNTS"": ""TEST0,TEST1"",
                    ""TEST0_CONSOLE_PRINTPREFIX"": ""json:printprefix:test0"",
                    ""TEST1_AT_ACCOUNTNAME"": ""json:account:test1"",
                    ""TEST1_AT_APPPASSWORD"": ""json:password:test1""
                }"
            },
            { "PRESENCE_ACCOUNTS", "TEST0" },
            { "TEST0_CONSOLE_PRINTPREFIX", "ignored:printprefix:test0" },
            { "TEST1_AT_ACCOUNTNAME", "ignored:account:test1" },
            { "TEST1_AT_APPPASSWORD", "ignored:password:test1" }
        };
        var reader = new EnvironmentConfigReader(env);
        Assert.AreEqual(2, reader.Count, JsonSerializer.Serialize(reader));
        Assert.IsTrue(reader.ContainsKey("TEST0"));
        Assert.IsTrue(reader.ContainsKey("TEST1"));
        Assert.AreEqual("json:printprefix:test0", reader["TEST0"][SocialNetwork.Console][NetworkCredentialType.PrintPrefix]);
        Assert.AreEqual("json:account:test1", reader["TEST1"][SocialNetwork.AT][NetworkCredentialType.AccountName]);
        Assert.AreEqual("json:password:test1", reader["TEST1"][SocialNetwork.AT][NetworkCredentialType.AppPassword]);
    }

    [TestMethod]
    [TestCategory("Unit")]
    public void Prefixes_MayHaveSpacesAndATrailingComma()
    {
        var reader = new EnvironmentConfigReader(new Dictionary<string, string>
        {
            [ConfigKeys.AccountsEnvKey] = " A, B ,",
            ["A_Console_PrintPrefix"] = "a>",
            ["B_Console_PrintPrefix"] = "b>"
        });

        Assert.AreEqual("A,B", string.Join(",", reader.Keys));
    }

    [TestMethod]
    [TestCategory("Unit")]
    public void Prefix_MayMatchTheStartOfOtherSettings()
    {
        var reader = new EnvironmentConfigReader(new Dictionary<string, string>
        {
            [ConfigKeys.AccountsEnvKey] = "HOME",
            ["HOME"] = "/home/someone",
            ["HOME_"] = "blank",
            ["HOME_DIR"] = "/home",
            ["HOMEBREW_AT_SCHOOL"] = "yes",
            ["HOME_Console_PrintPrefix"] = "home>"
        });

        Assert.AreEqual("home>", reader["HOME"].Single().Value.Single().Value);
    }

    [TestMethod]
    [TestCategory("Unit")]
    [DataRow("A,a", "A_Console_PrintPrefix", "lists an account more than once: A")]
    [DataRow("A,B", "A_Console_PrintPrefix", "No credentials found for account: B")]
    [DataRow("A", "A_Slak_IncomingWebhookUrl", "No credentials found for account: A")]
    [DataRow("A", "A_Console_Prefix", "Credential not recognised: A_Console_Prefix")]
    [DataRow(" , ", "A_Console_PrintPrefix", ConfigKeys.AccountsEnvKey)]
    public void Mistakes_AreExplained_WithoutTheValue(string accounts, string name, string expected)
    {
        var env = new Dictionary<string, string> { [ConfigKeys.AccountsEnvKey] = accounts, [name] = "SECRET" };

        var error = Assert.ThrowsExactly<ArgumentException>(() => new EnvironmentConfigReader(env));

        Assert.Contains(expected, error.Message);
        Assert.DoesNotContain("SECRET", error.Message);
    }

    [TestMethod]
    [TestCategory("Unit")]
    public void WebhookAndApp_AreReadSeparately()
    {
        var account = new EnvironmentConfigReader(new Dictionary<string, string>
        {
            [ConfigKeys.AccountsEnvKey] = "A",
            ["A_Slack_BotToken"] = "token",
            ["A_Slack_Channel"] = "channel",
            ["A_SlackWebhook_IncomingWebhookUrl"] = "webhook"
        })["A"];

        Assert.AreSequenceEqual([NetworkCredentialType.BotToken, NetworkCredentialType.Channel], account[SocialNetwork.Slack].Keys.Order().ToList());
        Assert.AreEqual(NetworkCredentialType.IncomingWebhookUrl, account[SocialNetwork.SlackWebhook].Single().Key);
    }

    [TestMethod]
    [TestCategory("Unit")]
    public void CredentialGivenTwice_IsExplained()
    {
        var env = new Dictionary<string, string>
        {
            [ConfigKeys.AccountsEnvKey] = "A",
            ["A_Console_PrintPrefix"] = "SECRET",
            ["A_CONSOLE_PRINTPREFIX"] = "SECRET"
        };

        var error = Assert.ThrowsExactly<ArgumentException>(() => new EnvironmentConfigReader(env));

        Assert.Contains("given more than once", error.Message);
        Assert.DoesNotContain("SECRET", error.Message);
    }
}
