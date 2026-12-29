using System.Diagnostics.CodeAnalysis;
using System.Text.Json;
using Presence.Posting.Lib.Constants;
using Presence.SocialFormat.Lib.Helpers;
using Presence.SocialFormat.Lib.Post;
using RestSharp;

namespace Presence.Posting.Lib.Connections.Slack;

public class SlackWebhookConnection : AbstractNetworkConnection
{
    private const int RATE_ms = 1000;
    private Uri? Webhook;

    [SetsRequiredMembers]
    public SlackWebhookConnection(SlackWebhookAccount account) : base(account)
    {
    }

    public override bool Connected => Webhook != null && Webhook.UriIsHttp();

    [MemberNotNull(nameof(Webhook))]
    private void RequireAuthenticated()
    {
        if (!Connected || Webhook == null) throw new InvalidOperationException("Not connected: call ConnectAsync first");
    }

    public override async Task<INetworkPostReference> PostAsync(CommonPost post, INetworkPostReference? replyTo = null)
    {
        RequireAuthenticated();

        // Images aren't posted to Slack yet (see #35)
        var slackPost = new SlackWebhookPost { Text = SlackMrkdwn.Compose(post) };

        var json = JsonSerializer.Serialize(slackPost);
        var request = new RestRequest().AddJsonBody(json);
        using var client = new RestClient(Webhook);

        await RateLimitAsync();
        var response = await client.PostAsync(request);

        if (!response.IsSuccessful)
        {
            // Anyone with the webhook's address can post to it, so it mustn't appear in errors
            throw new HttpRequestException($"Posting to Slack failed: {response.StatusCode} {response.Content}".TrimEnd(), response.ErrorException, response.StatusCode);
        }

        // Incoming webhooks don't return the post's ts, so the reference can't identify it (see #37)
        return new SlackWebhookPostReference(null, post);
    }

    protected override async Task<bool> ConnectImplementationAsync(INetworkAccount account)
    {
        Webhook = account.TryGetValue(NetworkCredentialType.IncomingWebhookUrl, out var url) && Uri.TryCreate(url, UriKind.Absolute, out var webhook) && webhook.UriIsHttp()
            ? webhook
            : throw new ArgumentException($"Missing or invalid credential: {NetworkCredentialType.IncomingWebhookUrl}", nameof(account));
        return Connected;
    }

    public override Task<bool> DeletePostAsync(INetworkPostReference reference)
    {
        throw new NotSupportedException("Incoming webhooks do not support post deletion");
    }

    protected override async Task RateLimitImplementationAsync(DateTime? lastAction)
    {
        if (lastAction == null) { return; }
        var now = DateTime.Now;
        var elapsed = now - lastAction.Value;
        if (elapsed.TotalMilliseconds < RATE_ms)
        {
            var delay = RATE_ms - elapsed.TotalMilliseconds;
            await Task.Delay((int)delay);
        }
    }

    protected override async Task DisconnectImplementationAsync()
    {
        Webhook = null;
    }
}