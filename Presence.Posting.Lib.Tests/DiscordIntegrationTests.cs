using Presence.Posting.Lib.Config;
using Presence.Posting.Lib.Connections;
using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.IO.Text;
using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Networks.Discord;
using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Tests;

namespace Presence.Posting.Lib.Tests;

/// <summary>Posts to a real channel (TEST4) and a real forum (TEST5) on Discord.</summary>
[TestClass]
[TestCategory("Integration")]
public class DiscordIntegrationTests
{
    private static async Task<INetworkConnection> ConnectAsync(string account = "TEST4")
    {
        var credentials = new EnvironmentConfigReader(Environment.GetEnvironmentVariables())[account][SocialNetwork.DiscordWebhook];
        var connection = ConnectionFactory.CreateConnection(account, SocialNetwork.DiscordWebhook, credentials);
        Assert.IsTrue(await connection.ConnectAsync());
        return connection;
    }

    private static CommonPost Compose(string markdown) => ComposeThread(markdown).Single();

    private static IEnumerable<CommonPost> ComposeThread(string markdown)
    {
        var thread = new DiscordThreadComposer().Compose(new MarkdownFormatParser().ToRequest(markdown));
        Assert.IsTrue(thread.Success, thread.ExceptionMessage);
        return thread.Posts;
    }

    [OnlineTest(OnlineTestAttribute.Discord)]
    public async Task Discord_Posts_AndDeletes()
    {
        await using var connection = await ConnectAsync();

        var posted = await connection.PostAsync(Compose($"Discord_Posts_AndDeletes: {DateTime.Now:O}"));

        Assert.IsTrue(await connection.DeletePostAsync(posted));
    }

    /// <summary>
    /// Left in place, for a person to check: every link works, "bold" is bold, the image has its description, and nobody was notified.
    /// </summary>
    [OnlineTest(OnlineTestAttribute.Discord)]
    public async Task Discord_Posts_LinksFormattingAndImage()
    {
        await using var connection = await ConnectAsync();
        var post = Compose($"Discord_Posts_LinksFormattingAndImage: {DateTime.Now:O} Read the [guide [in full]](https://instantiator.dev/presence), "
            + "or see https://instantiator.dev. A link whose text is an address shows where it leads: [https://instantiator.dev](https://instantiator.dev/presence). This is **bold**, and @everyone notifies nobody. #Presence");
        post.Images = [new CommonPostImage { SourceUrl = "file:///SampleData/icon.png", AltText = "The Presence icon" }];

        var posted = await connection.PostAsync(post);

        Assert.IsNotNull(posted.Link);
        Assert.IsTrue(post.Images.Single().Uploaded);
    }

    /// <summary>
    /// Leaves a forum post in place, for a person to check: it has the title, and the first message is inside it. The second is deleted.
    /// </summary>
    [OnlineTest(OnlineTestAttribute.Discord)]
    public async Task Discord_PostsAThreadInAForum_AndDeletesFromIt()
    {
        await using var connection = await ConnectAsync("TEST5");
        var title = $"Discord_PostsAThreadInAForum: {DateTime.Now:O}";

        var posted = (await connection.PostAsync(ComposeThread($"---\ntitle: {title}\n---\nThe first message.\n\nThe second message."))).ToList();

        Assert.HasCount(2, posted);
        Assert.IsNotNull(posted[0].NetworkReferences["thread_id"]);
        Assert.AreEqual(posted[0].NetworkReferences["thread_id"], posted[1].NetworkReferences["thread_id"]);
        Assert.IsTrue(await connection.DeletePostAsync(posted[1]));
    }
}
