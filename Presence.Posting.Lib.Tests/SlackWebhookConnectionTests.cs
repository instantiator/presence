using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using Presence.Posting.Lib.Connections;
using Presence.Posting.Lib.Connections.Slack;
using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Networks.Slack;
using Presence.SocialFormat.Lib.Post;

namespace Presence.Posting.Lib.Tests;

[TestClass]
[TestCategory("Unit")]
public class SlackWebhookConnectionTests
{
    private static string FreeLocalUrl()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return $"http://127.0.0.1:{((IPEndPoint)listener.LocalEndpoint).Port}/";
    }

    /// <summary>Starts a stand-in for the webhook on this machine.</summary>
    private static HttpListener StartWebhook(string url)
    {
        var webhook = new HttpListener();
        webhook.Prefixes.Add(url);
        webhook.Start();
        return webhook;
    }

    private static async Task<SlackWebhookConnection> ConnectTo(string webhookUrl)
    {
        var connection = new SlackWebhookConnection(new SlackWebhookAccount("TEST", new Dictionary<NetworkCredentialType, string?>
        {
            { NetworkCredentialType.IncomingWebhookUrl, webhookUrl }
        }));
        await connection.ConnectAsync();
        return connection;
    }

    private static CommonPost CreatePost(params SocialSnippet[] message)
        => new(0, SlackThreadComposer.SlackPostRenderRules) { Message = message };

    private static CommonPostImage Image(string? url, string altText = "A picture") => new() { SourceUrl = url, AltText = altText };

    /// <summary>Posts to a stand-in for Slack.</summary>
    /// <returns>What was sent, and what the caller gets.</returns>
    private static async Task<(JsonElement Sent, INetworkPostReference Reference)> Send(CommonPost post)
    {
        var url = FreeLocalUrl();
        using var webhook = StartWebhook(url);
        var connection = await ConnectTo(url);

        var posting = connection.PostAsync(post);
        var request = await webhook.GetContextAsync().WaitAsync(TimeSpan.FromSeconds(10));
        var sent = await JsonSerializer.DeserializeAsync<JsonElement>(request.Request.InputStream);
        request.Response.Close();
        return (sent, await posting);
    }

    /// <summary>Posts to a stand-in for Slack, which refuses.</summary>
    private static async Task<HttpRequestException> SendAndRefuse(CommonPost post, string reason)
    {
        var url = FreeLocalUrl();
        using var webhook = StartWebhook(url);
        var connection = await ConnectTo($"{url}services/SECRET");

        var posting = connection.PostAsync(post);
        var request = await webhook.GetContextAsync().WaitAsync(TimeSpan.FromSeconds(10));
        request.Response.StatusCode = (int)HttpStatusCode.BadRequest;
        request.Response.Close(System.Text.Encoding.UTF8.GetBytes(reason), willBlock: true);

        // if the post were sent again, this would wait for an answer
        return await Assert.ThrowsExactlyAsync<HttpRequestException>(() => posting.WaitAsync(TimeSpan.FromSeconds(10)));
    }

    /// <summary>The text of each block that has some.</summary>
    private static List<string> BlockTexts(JsonElement sent) => sent.GetProperty("blocks").EnumerateArray()
        .Where(block => block.GetProperty("type").GetString() == "section")
        .Select(block => block.GetProperty("text").GetProperty("text").GetString()!)
        .ToList();

    [TestMethod]
    public async Task Post_SendsOnlyTheMrkdwnText()
    {
        var url = FreeLocalUrl();
        using var webhook = StartWebhook(url);
        var connection = await ConnectTo(url);

        var posting = connection.PostAsync(CreatePost(new("a < b"), new("here", SnippetType.Link, "https://example.com/?a=1&b=2")));
        var request = await webhook.GetContextAsync().WaitAsync(TimeSpan.FromSeconds(10));
        var body = await JsonSerializer.DeserializeAsync<JsonElement>(request.Request.InputStream);
        request.Response.Close();
        await posting;

        var sent = body.EnumerateObject().Single();
        Assert.AreEqual("text", sent.Name);
        Assert.AreEqual("a &lt; b <https://example.com/?a=1&amp;b=2|here>", sent.Value.GetString());
    }

    [TestMethod]
    public async Task FailedPost_GivesSlacksReason_WithoutTheWebhookAddress()
    {
        var url = FreeLocalUrl();
        using var webhook = StartWebhook(url);
        var connection = await ConnectTo($"{url}services/SECRET");

        var posting = connection.PostAsync(CreatePost(new SocialSnippet("Hello")));
        var request = await webhook.GetContextAsync().WaitAsync(TimeSpan.FromSeconds(10));
        request.Response.StatusCode = (int)HttpStatusCode.NotFound;
        request.Response.Close("no_service"u8.ToArray(), willBlock: true);

        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => posting);
        Assert.AreEqual("Posting to Slack failed: NotFound no_service", error.Message);
        Assert.AreEqual(HttpStatusCode.NotFound, error.StatusCode);
        Assert.DoesNotContain("SECRET", error.ToString());
    }

    [TestMethod]
    public async Task FailedPost_HidesTheWebhookAddress_IfThePageQuotesIt()
    {
        var url = FreeLocalUrl();
        using var webhook = StartWebhook(url);
        var connection = await ConnectTo($"{url}services/SECRET");

        var posting = connection.PostAsync(CreatePost(new SocialSnippet("Hello")));
        var request = await webhook.GetContextAsync().WaitAsync(TimeSpan.FromSeconds(10));
        request.Response.StatusCode = (int)HttpStatusCode.BadGateway;
        request.Response.Close("No answer from /services/SECRET"u8.ToArray(), willBlock: true);

        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => posting);
        Assert.AreEqual("Posting to Slack failed: BadGateway No answer from (webhook)", error.Message);
    }

    [TestMethod]
    public async Task UnreachableWebhook_HidesItsAddress()
    {
        var connection = await ConnectTo($"{FreeLocalUrl()}services/SECRET");

        var error = await Assert.ThrowsExactlyAsync<HttpRequestException>(() => connection.PostAsync(CreatePost(new SocialSnippet("Hello"))));

        Assert.DoesNotContain("SECRET", error.ToString());
    }

    [TestMethod]
    public async Task PostBeforeConnecting_IsExplained()
    {
        var connection = await ConnectTo(FreeLocalUrl());
        await connection.DisconnectAsync();

        Assert.IsFalse(connection.Connected);
        await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => connection.PostAsync(CreatePost(new SocialSnippet("Hello"))));
    }

    [TestMethod]
    public async Task Images_AreSentInOrder_WithTheirAltText_BelowTheText()
    {
        var post = CreatePost(new("a < b"), new("here", SnippetType.Link, "https://example.com"));
        post.Images = [Image("https://example.com/1.png", "First"), Image("https://example.com/2.png", "Second")];

        var (sent, reference) = await Send(post);

        const string text = "a &lt; b <https://example.com|here>";
        var expected = JsonSerializer.Deserialize<JsonElement>($$$"""
            {"text":"{{{text}}}","blocks":[
            {"type":"section","text":{"type":"mrkdwn","verbatim":true,"text":"{{{text}}}"}},
            {"type":"image","image_url":"https://example.com/1.png","alt_text":"First"},
            {"type":"image","image_url":"https://example.com/2.png","alt_text":"Second"}]}
            """);
        Assert.IsTrue(JsonElement.DeepEquals(expected, sent), sent.GetRawText());
        Assert.IsTrue(post.Images.All(image => image.Uploaded));
        Assert.IsEmpty(reference.Notifications);
    }

    [TestMethod]
    public async Task PostWithOnlyAnImage_HasOnlyAnImageBlock()
    {
        var post = CreatePost();
        post.Images = [Image("https://example.com/1.png")];

        var (sent, _) = await Send(post);

        Assert.AreEqual("image", sent.GetProperty("blocks").EnumerateArray().Single().GetProperty("type").GetString());
    }

    /// <summary>Each block holds up to 3,000 characters.</summary>
    [TestMethod]
    [DataRow("line one\nline two ", "\n")]
    [DataRow("some words ", " ")]
    [DataRow("&", "")]
    [DataRow("長い", "")]
    [DataRow("a🧵", "")]
    public async Task LongText_WithAnImage_IsDividedBetweenBlocks(string part, string divider)
    {
        var post = CreatePost(new SocialSnippet(string.Concat(Enumerable.Repeat(part, 1601)).Trim()));
        post.Images = [Image("https://example.com/1.png")];

        var (sent, _) = await Send(post);

        var texts = BlockTexts(sent);
        Assert.IsGreaterThan(1, texts.Count);
        Assert.IsTrue(texts.All(text => text.Length <= 3000));
        Assert.AreEqual(sent.GetProperty("text").GetString(), string.Join(divider, texts));
        // JSON can't hold half an emoji, and the only & are those that begin an escape
        Assert.IsTrue(texts.All(text => !text.Contains('\uFFFD') && text.Replace("&amp;", string.Empty).All(c => c is not ('&' or ';'))));
    }

    [TestMethod]
    public async Task LinkAcrossTheEndOfABlock_IsKeptWhole()
    {
        var post = CreatePost(new(new string('a', 2980)), new("a long link", SnippetType.Link, "https://example.com/page"), new("end"));
        post.Images = [Image("https://example.com/1.png")];

        var (sent, _) = await Send(post);

        Assert.AreSequenceEqual([new string('a', 2980), "<https://example.com/page|a long link> end"], BlockTexts(sent));
    }

    [TestMethod]
    public async Task ImageAddress_WithASpace_IsEncoded()
    {
        var post = CreatePost(new SocialSnippet("Hello"));
        post.Images = [Image("https://example.com/a picture.png")];

        var (sent, _) = await Send(post);

        Assert.AreEqual("https://example.com/a%20picture.png", sent.GetProperty("blocks")[1].GetProperty("image_url").GetString());
    }

    [TestMethod]
    [DataRow("file:logo.png")]
    [DataRow("not an address")]
    [DataRow(null)]
    public async Task ImageThatIsNotOnTheWeb_IsLeftOut_WithAWarning(string? url)
    {
        var post = CreatePost(new SocialSnippet("Hello"));
        post.Images = [Image(url)];

        var (sent, reference) = await Send(post);

        Assert.AreEqual("""{"text":"Hello"}""", sent.GetRawText());
        var warning = reference.Notifications.Single();
        Assert.AreEqual(NetworkPostNotificationSeverity.Warning, warning.Severity);
        Assert.AreEqual($"Image not posted: {url ?? "A picture"}. A Slack webhook can only show images that are on the web (https://...). To post this one, use the Slack network.", warning.Message);
        Assert.IsFalse(post.Images[0].Uploaded);
    }

    [TestMethod]
    public async Task PostWithNothingElseToSend_NamesTheImagesLeftOut()
    {
        var url = FreeLocalUrl();
        using var webhook = StartWebhook(url);
        var connection = await ConnectTo(url);
        var post = CreatePost();
        post.Images = [Image("file:1.png"), Image("file:2.png")];

        var error = await Assert.ThrowsExactlyAsync<InvalidOperationException>(
            () => connection.PostAsync(post).WaitAsync(TimeSpan.FromSeconds(10)));

        Assert.AreEqual(
            "There was nothing to post. Image not posted: file:1.png. A Slack webhook can only show images that are on the web (https://...). To post this one, use the Slack network. "
            + "Image not posted: file:2.png. A Slack webhook can only show images that are on the web (https://...). To post this one, use the Slack network.", error.Message);
    }

    [TestMethod]
    public async Task WebImage_IsStillSent_WhenAnotherCannotBe()
    {
        var post = CreatePost(new SocialSnippet("Hello"));
        post.Images = [Image("file:logo.png"), Image("https://example.com/1.png")];

        var (sent, reference) = await Send(post);

        Assert.AreEqual("https://example.com/1.png", sent.GetProperty("blocks")[1].GetProperty("image_url").GetString());
        Assert.HasCount(1, reference.Notifications);
        Assert.AreSequenceEqual([false, true], post.Images.Select(image => image.Uploaded));
    }

    [TestMethod]
    public async Task PostRefusedWithImages_NamesThem_AndIsNotSentAgain()
    {
        var post = CreatePost(new SocialSnippet("Hello"));
        post.Images = [Image("https://example.com/1.png"), Image("https://example.com/2.png")];

        var error = await SendAndRefuse(post, "invalid_blocks at /services/SECRET");

        Assert.AreEqual(
            "Slack refused this post, probably because of its images: https://example.com/1.png, https://example.com/2.png. "
            + "Each must be a public PNG, JPEG or GIF. Slack said: BadRequest invalid_blocks at (webhook)", error.Message);
        Assert.AreEqual(HttpStatusCode.BadRequest, error.StatusCode);
        Assert.IsFalse(post.Images.Any(image => image.Uploaded));
    }

    [TestMethod]
    public async Task PostRefusedWithoutImages_KeepsItsMessage()
    {
        var error = await SendAndRefuse(CreatePost(new SocialSnippet("Hello")), "invalid_payload");

        Assert.AreEqual("Posting to Slack failed: BadRequest invalid_payload", error.Message);
    }

    /// <summary>Posts an image to a stand-in for Slack, which gives each of these answers in turn, then closes.</summary>
    /// <returns>What was sent each time, and what the caller gets.</returns>
    private static async Task<(List<JsonElement> Sent, Task<INetworkPostReference> Posting)> SendImage(string text, string setting, params int[] answers)
    {
        var url = FreeLocalUrl();
        using var webhook = StartWebhook(url);
        var connection = new SlackWebhookConnection(new SlackWebhookAccount("TEST", new Dictionary<NetworkCredentialType, string?>
        {
            [NetworkCredentialType.IncomingWebhookUrl] = url,
            [NetworkCredentialType.IfImageRefused] = setting
        }))
        { Time = new InstantTime() };
        await connection.ConnectAsync();
        var post = CreatePost(new SocialSnippet(text));
        post.Images = [Image("https://example.com/1.png"), Image("https://example.com/2.png")];

        var posting = connection.PostAsync(post);
        var sent = new List<JsonElement>();
        foreach (var answer in answers)
        {
            var request = await webhook.GetContextAsync().WaitAsync(TimeSpan.FromSeconds(10));
            sent.Add(await JsonSerializer.DeserializeAsync<JsonElement>(request.Request.InputStream));
            request.Response.StatusCode = answer;
            request.Response.Close();
        }
        // if it were sent again, this would wait for an answer
        await Task.WhenAny(posting, Task.Delay(TimeSpan.FromSeconds(10)));
        Assert.IsTrue(posting.IsCompleted);
        return (sent, posting);
    }

    [TestMethod]
    public async Task PostRefusedForItsImages_IsSentWithoutThem_IfTheyMayBeSkipped()
    {
        var (sent, posting) = await SendImage("Hello", "skip", 400, 200);

        Assert.AreEqual("""{"text":"Hello"}""", sent[1].GetRawText());
        Assert.AreSequenceEqual(
            ["Image not posted: https://example.com/1.png. Slack refused this post's images. Each must be a public PNG, JPEG or GIF.",
                "Image not posted: https://example.com/2.png. Slack refused this post's images. Each must be a public PNG, JPEG or GIF."],
            (await posting).Notifications.Select(warning => warning.Message));
    }

    [TestMethod]
    public async Task ExtraImagesThatAreAllRefused_AreAnError()
    {
        var (sent, posting) = await SendImage("(continued...)", "skip", 400);

        var error = await Assert.ThrowsExactlyAsync<InvalidOperationException>(() => posting);
        Assert.StartsWith("This post was only for extra images, and none of them could be posted. Image not posted: https://example.com/1.png. ", error.Message);
        Assert.HasCount(1, sent);
    }

    /// <summary>Only a clear refusal means that nothing was posted. Otherwise, sending it again could post it twice.</summary>
    [TestMethod]
    [DataRow("Hello", "stop", 400)]
    [DataRow("", "skip", 400)]
    [DataRow("Hello", "skip", 404)]
    [DataRow("Hello", "skip", 503)]
    [DataRow("Hello", "skip", 400, 400)]
    [DataRow("Hello", "skip", 400, 503)]
    public async Task OtherFailures_AreNotTriedAgain(string text, string setting, params int[] answers)
    {
        var (sent, posting) = await SendImage(text, setting, answers);

        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => posting);
        Assert.HasCount(answers.Length, sent);
    }
}
