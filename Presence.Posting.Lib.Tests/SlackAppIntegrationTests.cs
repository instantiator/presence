using Presence.Posting.Lib.Config;
using Presence.Posting.Lib.Connections;
using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Networks.Slack;
using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Tests;

namespace Presence.Posting.Lib.Tests;

/// <summary>Posts to a real channel on Slack, through a Slack app.</summary>
[TestClass]
[TestCategory("Integration")]
public class SlackAppIntegrationTests
{
    private static async Task<INetworkConnection> ConnectAsync()
    {
        var credentials = new EnvironmentConfigReader(Environment.GetEnvironmentVariables())["TEST2"][SocialNetwork.Slack];
        var connection = ConnectionFactory.CreateConnection("TEST2", SocialNetwork.Slack, credentials);
        Assert.IsTrue(await connection.ConnectAsync());
        return connection;
    }

    private static List<CommonPost> Compose(params SocialSnippet[] message)
    {
        var thread = new SlackAppThreadComposer().Compose(new ThreadCompositionRequest { Message = message });
        Assert.IsTrue(thread.Success, thread.ExceptionMessage);
        return thread.Posts.ToList();
    }

    [OnlineTest(OnlineTestAttribute.SlackApi)]
    public async Task SlackConnection_Deletes_Post()
    {
        await using var connection = await ConnectAsync();

        var posted = await connection.PostAsync(Compose(new SocialSnippet($"SlackConnection_Deletes_Post: {DateTime.Now:O}")).Single());

        Assert.IsTrue(await connection.DeletePostAsync(posted));
    }

    /// <summary>Left in place, for a person to check: the first post shows the icon, with its description, and the second is a reply to it.</summary>
    [OnlineTest(OnlineTestAttribute.SlackApi)]
    public async Task SlackConnection_Posts_ThreadWithLocalImage()
    {
        await using var connection = await ConnectAsync();
        var posts = Compose(
            new($"SlackConnection_Posts_ThreadWithLocalImage: {DateTime.Now:O}"),
            new() { SnippetType = SnippetType.Break },
            new("This is a reply"));
        posts[0].Images = [new CommonPostImage { SourceUrl = "file:///SampleData/icon.png", AltText = "The Presence icon" }];

        var posted = (await connection.PostAsync(posts)).ToList();

        Assert.HasCount(2, posted);
        Assert.AreEqual(posted[0].NetworkReferences["ts"], posted[1].NetworkReferences["thread_ts"]);
        Assert.IsTrue(posts[0].Images.Single().Uploaded);
    }
}
