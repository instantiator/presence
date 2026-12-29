using Presence.SocialFormat.Lib.Helpers;

namespace Presence.SocialFormat.Lib.Tests;

/// <summary>
/// Checks that real websites can be read. These need the internet, but no accounts, and post nothing.
/// </summary>
[TestClass]
[TestCategory("Integration")]
public class PublicSiteTests(TestContext context)
{
    private const string Site = "https://instantiator.dev";

    /// <summary>
    /// Gives a warning in place of a result if the site is unavailable, so that a failure is always a fault in our code.
    /// </summary>
    [TestInitialize]
    public async Task RequireSite()
    {
        try
        {
            using var http = new HttpClient();
            (await http.GetAsync(Site)).EnsureSuccessStatusCode();
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            var warning = $"{Site} is unavailable, so this test was skipped: {e.Message}";
            context.DisplayMessage(MessageLevel.Warning, warning);
            Assert.Inconclusive(warning);
        }
    }

    [TestMethod]
    [DataRow("/", true, false)]
    [DataRow("/presence/images/icon.png", true, true)]
    [DataRow("/no-such-page", false, false)]
    public async Task Metadata_DescribesThePage(string path, bool expectExists, bool expectImage)
    {
        var metadata = await new Uri(Site + path).GetMetadataAsync();

        Assert.AreEqual(expectExists, metadata.Exists);
        Assert.AreEqual(expectImage, metadata.IsImage);
    }

    [TestMethod]
    public async Task Content_CanBeRead()
    {
        using var reader = new StreamReader(await new Uri(Site).GetStreamAsync());

        Assert.Contains("<html", await reader.ReadToEndAsync());
    }
}
