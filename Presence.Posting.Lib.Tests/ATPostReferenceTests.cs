using Presence.Posting.Lib.Connections.AT;

namespace Presence.Posting.Lib.Tests;

[TestClass]
[TestCategory("Unit")]
public class ATPostReferenceTests
{
    [TestMethod]
    public void ATPostReference_ReadsUri()
    {
        const string uri = "at://did:plc:test/app.bsky.feed.post/key1";
        var reference = new ATPostReference(uri, "cid1", "bsky.social", "test.example");

        Assert.AreEqual("did:plc:test", reference.Did);
        Assert.AreEqual("key1", reference.RKey);
        var expected = new Dictionary<string, string?>
        {
            { "uri", uri },
            { "did", "did:plc:test" },
            { "cid", "cid1" },
            { "rkey", "key1" },
            { "link", "https://bsky.app/profile/test.example/post/key1" }
        };
        Assert.AreEquivalent(expected.ToList(), reference.NetworkReferences.ToList());
    }

    [TestMethod]
    [DataRow("")]
    [DataRow("https://bsky.app/profile/test.example/post/key1")]
    [DataRow("at://did:plc:test/app.bsky.feed.post")]
    [DataRow("at://did:plc:test/app.bsky.feed.post/")]
    [DataRow("at://did:plc:test/app.bsky.feed.post/key1/extra")]
    public void ATPostReference_InvalidUri_Throws(string uri)
        => Assert.ThrowsExactly<ArgumentException>(() => new ATPostReference(uri, "cid1", "bsky.social", "test.example"));

    [TestMethod]
    public void ATPostReference_MissingCid_Throws()
        => Assert.ThrowsExactly<ArgumentException>(() => new ATPostReference("at://did:plc:test/app.bsky.feed.post/key1", " ", "bsky.social", "test.example"));
}
