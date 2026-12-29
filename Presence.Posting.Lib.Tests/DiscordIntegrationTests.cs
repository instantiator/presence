using Presence.Posting.Lib.Config;
using Presence.Posting.Lib.Connections;
using Presence.SocialFormat.Lib.DTO;
using Presence.SocialFormat.Lib.IO.Text;
using Presence.SocialFormat.Lib.Networks;
using Presence.SocialFormat.Lib.Networks.Discord;
using Presence.SocialFormat.Lib.Post;
using Presence.SocialFormat.Lib.Tests;

namespace Presence.Posting.Lib.Tests;

/// <summary>Posts to a real channel on Discord.</summary>
[TestClass]
[TestCategory("Integration")]
public class DiscordIntegrationTests
{
    private static async Task<INetworkConnection> ConnectAsync()
    {
        var credentials = new EnvironmentConfigReader(Environment.GetEnvironmentVariables())["TEST4"][SocialNetwork.DiscordWebhook];
        var connection = ConnectionFactory.CreateConnection("TEST4", SocialNetwork.DiscordWebhook, credentials);
        Assert.IsTrue(await connection.ConnectAsync());
        return connection;
    }

    private static CommonPost Compose(string markdown)
    {
        var thread = new DiscordThreadComposer().Compose(new MarkdownFormatParser().ToRequest(markdown));
        Assert.IsTrue(thread.Success, thread.ExceptionMessage);
        return thread.Posts.Single();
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
}
