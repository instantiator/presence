using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;

namespace Presence.SocialFormat.Lib.Tests;

/// <summary>
/// A website on this machine, so that tests don't need the internet.
/// </summary>
internal sealed class LocalServer : IDisposable
{
    private readonly HttpListener listener = new();

    public LocalServer()
    {
        using (var free = new TcpListener(IPAddress.Loopback, 0))
        {
            free.Start();
            Url = $"http://127.0.0.1:{((IPEndPoint)free.LocalEndpoint).Port}";
        }
        listener.Prefixes.Add($"{Url}/");
        listener.Start();
        _ = AnswerAsync();
    }

    /// <summary>The site's address, with no slash at the end.</summary>
    public string Url { get; }

    /// <summary>Each request received, eg. <c>HEAD /page</c>.</summary>
    public ConcurrentQueue<string> Requests { get; } = [];

    public void Dispose() => listener.Close();

    private async Task AnswerAsync()
    {
        try
        {
            while (true) { Answer(await listener.GetContextAsync()); }
        }
        catch (Exception) when (!listener.IsListening)
        {
            // The test has finished
        }
    }

    private void Answer(HttpListenerContext context)
    {
        var (method, path) = (context.Request.HttpMethod, context.Request.Url?.AbsolutePath);
        Requests.Enqueue($"{method} {path}");
        (context.Response.StatusCode, context.Response.ContentType) = path switch
        {
            "/page" => (200, "text/html"),
            "/photo.PNG" => (200, "application/octet-stream"),
            "/drawing" => (200, "image/svg+xml"),
            "/picture" => (200, "image/png"),
            "/picture-without-head" => method == "HEAD" ? (405, "text/html") : (200, "image/png"),
            "/picture-that-breaks" => (method == "HEAD" ? 200 : 500, "image/png"),
            "/private" => (403, "text/html"),
            "/webhook" => (200, "text/plain"),
            "/webhook-that-breaks" => Requests.Count > 1 ? (503, "text/plain") : (200, "text/plain"),
            "/webhook-that-refuses-images" => (new StreamReader(context.Request.InputStream).ReadToEnd().Contains("image_url") ? 400 : 200, "text/plain"),
            "/gone" => (410, "text/html"),
            _ => (404, "text/html")
        };
        context.Response.Close();
    }
}
