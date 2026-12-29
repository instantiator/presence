using Presence.SocialFormat.Lib.Helpers;

namespace Presence.SocialFormat.Lib.Tests;

/// <summary>
/// Checks that real websites can be read. These need the internet, but no accounts, and post nothing.
/// </summary>
[TestClass]
[TestCategory("Integration")]
public class PublicSiteTests
{
    private const string Site = OnlineTestAttribute.Website;

    [OnlineTest(Site)]
    [DataRow("/", true, false)]
    [DataRow("/presence/images/icon.png", true, true)]
    [DataRow("/no-such-page", false, false)]
    public async Task Metadata_DescribesThePage(string path, bool expectExists, bool expectImage)
    {
        var metadata = await new Uri(Site + path).GetMetadataAsync();

        Assert.AreEqual(expectExists, metadata.Exists);
        Assert.AreEqual(expectImage, metadata.IsImage);
    }

    [OnlineTest(Site)]
    public async Task Content_CanBeRead()
    {
        using var reader = new StreamReader(await new Uri(Site).GetStreamAsync());

        Assert.Contains("<html", await reader.ReadToEndAsync());
    }
}
