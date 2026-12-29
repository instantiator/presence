using Presence.SocialFormat.Lib.Helpers;

namespace Presence.SocialFormat.Lib.Tests;

[TestClass]
public class UriTests
{
    [TestMethod]
    [TestCategory("Unit")]
    [DataRow("file:/SampleData/icon.png")]
    [DataRow("file:///SampleData/icon.png")]
    public void PathString_ToUri_Succeeds(string str)
    {
        var uriStr = "file://" + Path.GetFullPath(str.Substring("file:".Length).TrimStart('/'));
        Uri.TryCreate(uriStr, UriKind.Absolute, out var result);
        Assert.IsNotNull(result, $"{uriStr}");

        var uri = str.ToUri();
        Assert.IsNotNull(uri, $"{str}");
    }

    [TestMethod]
    [TestCategory("Unit")]
    [DataRow("http://instantiator.dev")]
    [DataRow("http://instantiator.dev/")]
    [DataRow("https://instantiator.dev")]
    [DataRow("https://instantiator.dev/")]
    public void UrlString_ToUri_Succeeds(string str)
    {
        var uri = str.ToUri();
        Assert.IsNotNull(uri, $"{str}");
    }

    [TestMethod]
    [TestCategory("Unit")]
    public async Task File_CanBeDescribedAndRead()
    {
        var uri = "file:///SampleData/icon.png".ToUri();
        Assert.IsNotNull(uri);

        var metadata = await uri.GetMetadataAsync();
        Assert.IsTrue(metadata.Exists);
        Assert.IsTrue(metadata.IsFile);
        Assert.IsTrue(metadata.IsImage);
        Assert.AreEqual("image/png", metadata.MimeType);

        using var stream = await uri.GetStreamAsync();
        Assert.AreEqual(new FileInfo("SampleData/icon.png").Length, stream.Length);
    }
}
