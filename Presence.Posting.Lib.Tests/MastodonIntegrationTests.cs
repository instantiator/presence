using Presence.Posting.Lib.Config;
using Presence.Posting.Lib.Connections;
using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.IO.Text;
using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Networks.Mastodon;
using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Tests;

namespace Presence.Posting.Lib.Tests;

/// <summary>Posts to a real account on mastodon.social.</summary>
[TestClass]
[TestCategory("Integration")]
public class MastodonIntegrationTests
{
    private static async Task<INetworkConnection> ConnectAsync()
    {
        var credentials = new EnvironmentConfigReader(Environment.GetEnvironmentVariables())["TEST3"][SocialNetwork.Mastodon];
        var connection = ConnectionFactory.CreateConnection("TEST3", SocialNetwork.Mastodon, credentials);
        Assert.IsTrue(await connection.ConnectAsync());
        return connection;
    }

    private static IEnumerable<CommonPost> Compose(ThreadCompositionRequest request)
    {
        var thread = new MastodonThreadComposer().Compose(request);
        Assert.IsTrue(thread.Success, thread.ExceptionMessage);
        return thread.Posts;
    }

    [OnlineTest(OnlineTestAttribute.Mastodon)]
    public async Task Mastodon_PostsThread_AndDeletesIt()
    {
        await using var connection = await ConnectAsync();
        var thread = Compose(new ThreadCompositionRequest
        {
            Message = [new($"Mastodon_PostsThread_AndDeletesIt: {DateTime.Now:O}"), new() { SnippetType = SnippetType.Break }, new("The second post")]
        });

        IEnumerable<INetworkPostReference> posted = [];
        try
        {
            posted = await connection.PostAsync(thread);
        }
        catch (ThreadPostingException e)
        {
            posted = e.Posted;
            throw;
        }
        finally
        {
            foreach (var post in posted) { Assert.IsTrue(await connection.DeletePostAsync(post)); }
        }

        Assert.HasCount(2, posted);
        Assert.IsTrue(posted.All(post => post.Link?.StartsWith("https://mastodon.social/", StringComparison.Ordinal) == true));
    }

    /// <summary>Left in place, so that a person can check how it looks.</summary>
    [OnlineTest(OnlineTestAttribute.Mastodon)]
    public async Task Mastodon_Posts_LinksTagsAndImage()
    {
        await using var connection = await ConnectAsync();
        var request = new MarkdownFormatParser().ToRequest(
            $"Mastodon_Posts_LinksTagsAndImage: {DateTime.Now:O} Read the [guide](https://instantiator.dev/presence), or see https://instantiator.dev. #Presence");
        var post = Compose(request).Single();
        post.Images = [new CommonPostImage { SourceUrl = "file:///SampleData/icon.png", AltText = "The Presence icon" }];

        var posted = await connection.PostAsync(post);

        Assert.IsNotNull(posted.Link);
        Assert.IsTrue(post.Images.Single().Uploaded);
    }
}
