using System.Text.Json;
using Presence.SocialFormat.Lib.Constants;
using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.IO;
using Presence.SocialFormat.Lib.Post;

namespace Presence.SocialFormat.Lib.Tests;

/// <summary>Reading requests and threads from files. The tests of the tools cover standard input.</summary>
[TestClass]
[TestCategory("Unit")]
public class InputTests
{
    [TestMethod]
    public void JsonRequest_IsRead()
    {
        var request = ThreadCompositionRequestInputReader.Decode(ThreadCompositionRequestInputFormat.JSON, "SampleData/simple-snippets.json");

        Assert.AreSequenceEqual(["Hello world!", "instantiator"], request.Message.Select(s => s.Text));
        var link = request.Message.Last();
        Assert.AreEqual(SnippetType.Link, link.SnippetType);
        Assert.AreEqual("https://instantiator.dev", link.Reference);
        Assert.AreEqual("A photo of Lewis", link.Images.Single().Alt);
        Assert.AreSequenceEqual(["#Sample", "#Message"], request.Tags.Select(s => s.Text));
    }

    [TestMethod]
    public void MarkdownRequest_IsRead()
    {
        var request = ThreadCompositionRequestInputReader.Decode(ThreadCompositionRequestInputFormat.MD, "SampleData/SimpleThread.md");

        Assert.AreEqual("https://instantiator.dev/presence", request.Message.First(s => s.SnippetType == SnippetType.Link).Reference);
        Assert.HasCount(5, request.Tags);
    }

    [TestMethod]
    public void PropertyNames_MayBeInAnyCase()
    {
        var request = ReadRequest("""{ "MESSAGE": [{ "Text": "Hello", "SNIPPETTYPE": "Link" }] }""");

        Assert.AreEqual("Hello", request.Message.Single().Text);
        Assert.AreEqual(SnippetType.Link, request.Message.Single().SnippetType);
    }

    [TestMethod]
    [DataRow("""{ "messages": [] }""", "messages")]
    [DataRow("""{ "message": [{ "snippetType": "video" }] }""", "$.message[0].snippetType")]
    [DataRow("Hello", "LineNumber: 0")]
    public void MistakeInJson_IsLocated(string json, string expected)
    {
        var error = Assert.ThrowsExactly<JsonException>(() => ReadRequest(json));

        Assert.Contains("isn't the JSON expected", error.Message);
        Assert.Contains(expected, error.Message);
    }

    [TestMethod]
    [DataRow("")]
    [DataRow(" \n")]
    [DataRow("null")]
    public void NoData_IsExplained(string json)
    {
        var error = Assert.ThrowsExactly<InvalidDataException>(() => ReadRequest(json));

        Assert.EndsWith("contains no data", error.Message);
    }

    [TestMethod]
    public void MissingFile_IsNamed()
    {
        var error = Assert.ThrowsExactly<FileNotFoundException>(() => ThreadCompositionResponseInputReader.Decode("missing.json"));

        Assert.AreEqual("Input file not found: missing.json", error.Message);
    }

    [TestMethod]
    [DataRow("thread.json", ThreadCompositionRequestInputFormat.JSON)]
    [DataRow("folder.md/thread.JSON", ThreadCompositionRequestInputFormat.JSON)]
    [DataRow("thread.v2.md", ThreadCompositionRequestInputFormat.MD)]
    [DataRow(null, null)]
    public void Format_ComesFromTheFileName(string? path, ThreadCompositionRequestInputFormat? expected)
        => Assert.AreEqual(expected, ThreadCompositionRequestInputReader.DetectFormat(path));

    [TestMethod]
    public void UnknownFileType_IsNotSupported()
        => Assert.ThrowsExactly<NotSupportedException>(() => ThreadCompositionRequestInputReader.DetectFormat("thread.txt"));

    private static ThreadCompositionRequest ReadRequest(string json)
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, json);
            return ThreadCompositionRequestInputReader.Decode(ThreadCompositionRequestInputFormat.JSON, path);
        }
        finally
        {
            File.Delete(path);
        }
    }
}
