using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.IO.Text;
using Presence.SocialFormat.Lib.Post;

namespace Presence.SocialFormat.Lib.Tests;

[TestClass]
[TestCategory("Unit")]
public class CheckLinksTests
{
    private static ThreadCompositionRequest Parse(string markdown) => new MarkdownFormatParser().ToRequest(markdown);

    [TestMethod]
    [DataRow("[text]", "/page", SnippetType.Link)]
    [DataRow("[text]", "/private", SnippetType.Link)]
    [DataRow("[text]", "/picture-without-head", SnippetType.Link)]
    [DataRow("![text]", "/picture", SnippetType.Image)]
    [DataRow("![text]", "/photo.PNG", SnippetType.Image)]
    [DataRow("![text]", "/picture-without-head", SnippetType.Image)]
    [DataRow("![text]", "/page", SnippetType.Link)]
    public async Task LinkThatExists_IsAccepted(string markdown, string path, SnippetType expected)
    {
        using var server = new LocalServer();
        var request = Parse($"{markdown}({server.Url}{path})");

        await request.CheckLinksAsync();

        Assert.AreEqual(expected, request.Message.Single().SnippetType);
    }

    [TestMethod]
    [DataRow("[text]", "/missing")]
    [DataRow("[text]", "/gone")]
    [DataRow("![text]", "/missing.png")]
    public async Task LinkThatDoesNotExist_IsReported(string markdown, string path)
    {
        using var server = new LocalServer();
        var request = Parse($"{markdown}({server.Url}{path})");

        var error = await Assert.ThrowsExactlyAsync<InvalidDataException>(() => request.CheckLinksAsync());

        Assert.AreEqual($"Link not found: {server.Url}{path}", error.Message);
    }

    [TestMethod]
    public async Task SiteThatDoesNotAnswer_IsNamed()
    {
        string url;
        using (var server = new LocalServer()) { url = server.Url; }

        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => Parse($"[text]({url}/page)").CheckLinksAsync());

        Assert.StartsWith($"Could not reach {url}/page", error.Message);
    }

    [TestMethod]
    public async Task EachLink_IsRequestedOnce_AndAddressesByThemselvesAreNot()
    {
        using var server = new LocalServer();
        var request = Parse($"[text]({server.Url}/page) {server.Url}/missing");
        Assert.IsEmpty(server.Requests, "Parsing should not use the network");

        await request.CheckLinksAsync();

        Assert.AreEqual("HEAD /page", server.Requests.Single());
    }

    [TestMethod]
    public async Task ImageFile_IsRecognised_IgnoringCase()
    {
        var path = Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid()}.PNG");
        File.Copy("SampleData/icon.png", path);
        try
        {
            var request = Parse($"![text]({new Uri(path)})");
            await request.CheckLinksAsync();
            Assert.AreEqual(SnippetType.Image, request.Message.Single().SnippetType);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
