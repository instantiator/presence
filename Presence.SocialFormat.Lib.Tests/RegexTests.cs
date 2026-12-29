using System.Text.RegularExpressions;
using Presence.SocialFormat.Lib.Constants;

namespace Presence.SocialFormat.Lib.Tests;

[TestClass]
[TestCategory("Unit")]
public class RegexTests
{
    [TestMethod]
    [DataRow("[text](https://example.com)", "text", "https://example.com")]
    [DataRow("[This is a link](https://example.com/a_(b))", "This is a link", "https://example.com/a_(b)")]
    [DataRow("[a](https://example.com/1),[b](https://example.com/2)", "a", "https://example.com/1")]
    [DataRow("([text](https://example.com))", "text", "https://example.com")]
    [DataRow("[1] see [text](https://example.com)", "text", "https://example.com")]
    [DataRow("[a [b] c](https://example.com)", "a [b] c", "https://example.com")]
    public void MdLinkRegex_FindsTheFirstLink(string input, string expectedText, string expectedUri)
    {
        var match = Regex.Match(input, RegexConstants.MdLinkRegex);

        Assert.AreEqual(expectedText, match.Groups["text"].Value);
        Assert.AreEqual(expectedUri, match.Groups["uri"].Value);
    }
}
