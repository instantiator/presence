using System.Net;
using System.Runtime.CompilerServices;

namespace Presence.SocialFormat.Lib.Tests;

/// <summary>
/// A test that uses the internet. It gives a warning, not a failure, if a site it needs is unavailable.
/// </summary>
[AttributeUsage(AttributeTargets.Method)]
internal sealed class OnlineTestAttribute : TestMethodAttribute
{
    public const string Bluesky = "https://bsky.social/xrpc/_health";
    public const string Discord = "https://discord.com/api/v10/gateway";
    public const string Mastodon = "https://mastodon.social/health";
    public const string Slack = "https://hooks.slack.com";
    public const string SlackApi = "https://slack.com/api/api.test";
    public const string Website = "https://instantiator.dev";

    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(30) };

    private readonly string[] sites;

    /// <param name="site">An address on the site that the test needs. Any answer but a server error means that it's available.</param>
    /// <param name="otherSite">Another site, if the test needs two.</param>
    /// <param name="path">Leave this out: the compiler fills it in.</param>
    /// <param name="line">Leave this out: the compiler fills it in.</param>
    public OnlineTestAttribute(string site, string? otherSite = null, [CallerFilePath] string path = "", [CallerLineNumber] int line = -1) : base(path, line)
    {
        sites = otherSite == null ? [site] : [site, otherSite];
    }

    public override async Task<TestResult[]> ExecuteAsync(ITestMethod testMethod)
    {
        var results = await base.ExecuteAsync(testMethod);
        foreach (var result in results)
        {
            if (result.TestFailureException is { } error && await IsOutageAsync(error, sites))
            {
                result.Outcome = UnitTestOutcome.Inconclusive;
#pragma warning disable MSTESTEXP // An attribute has no other way to show a warning
                TestContext.Current?.DisplayMessage(MessageLevel.Warning, $"{testMethod.TestMethodName} was skipped, as a site is unavailable: {error.GetBaseException().Message}");
#pragma warning restore MSTESTEXP
            }
        }
        return results;
    }

    /// <summary>
    /// Whether a test failed because a site is unavailable, and not because of a fault in our code.
    ///
    /// NB. Our code could fail to reach a site by asking for the wrong address. So unless the site itself reported an error,
    /// or took too long, this asks the site separately, without using our code.
    /// </summary>
    internal static async Task<bool> IsOutageAsync(Exception error, params string[] sites)
    {
        for (var cause = error; cause != null; cause = cause.InnerException)
        {
            if (cause is TimeoutException or HttpRequestException { StatusCode: >= HttpStatusCode.InternalServerError }) { return true; }
        }

        var available = await Task.WhenAll(sites.Select(IsAvailableAsync));
        return available.Contains(false);
    }

    private static async Task<bool> IsAvailableAsync(string site)
    {
        try
        {
            using var response = await Http.GetAsync(site);
            return response.StatusCode < HttpStatusCode.InternalServerError;
        }
        catch (Exception e) when (e is HttpRequestException or TaskCanceledException)
        {
            return false;
        }
    }
}
