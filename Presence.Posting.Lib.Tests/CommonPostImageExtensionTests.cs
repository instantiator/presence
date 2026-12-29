using Presence.Posting.Lib.Helpers;
using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Tests;

namespace Presence.Posting.Lib.Tests;

[TestClass]
[TestCategory("Unit")]
public class CommonPostImageExtensionTests
{
    [TestMethod]
    public async Task Image_IsReadFromAFile_OrTheWeb()
    {
        using var site = new LocalServer();

        var file = await ImageAt("file:SampleData/icon.png").ReadAsync(CancellationToken.None);
        var web = await ImageAt($"{site.Url}/picture").ReadAsync(CancellationToken.None);

        Assert.AreSequenceEqual(await File.ReadAllBytesAsync("SampleData/icon.png"), file.Data);
        Assert.AreEqual("image/png", file.MimeType);
        Assert.AreEqual("image/png", web.MimeType);
    }

    [TestMethod]
    [DataRow("file:///missing.png", "Image not found")]
    [DataRow("file:Presence.Posting.Lib.Tests.deps.json", "Uri target is not an image")]
    [DataRow(" ", "Could not parse image uri")]
    [DataRow(null, "Could not parse image uri")]
    public async Task Image_ThatCannotBeUsed_IsExplained(string? address, string expected)
    {
        var error = await Assert.ThrowsExactlyAsync<ArgumentException>(() => ImageAt(address).ReadAsync(CancellationToken.None));

        Assert.StartsWith(expected, error.Message);
    }

    private static CommonPostImage ImageAt(string? address) => new() { SourceUrl = address, AltText = "alt text" };
}
