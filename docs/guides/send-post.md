# Post to a social network

`Presence.Posting.Lib` provides a `ConnectionFactory` class which can create and configure connections to each known social network.

Each network needs its own credentials. See: [Configuration](configuration.md#credentials)

```csharp
var env = new Dictionary<NetworkCredentialType, string?>
{
    { NetworkCredentialType.AccountName, "your-account-name.bsky.social" },
    { NetworkCredentialType.AppPassword, "your-application-password" }
};

var connection = ConnectionFactory.CreateConnection("TEST1", SocialNetwork.AT, env);
await connection.ConnectAsync();
var post = new CommonPost(0, ATThreadComposer.AtPostRenderRules)
{
    Message = [new SocialSnippet($"ATConnection_Posts: {DateTime.Now:O}")]
};
var result = await connection.PostAsync(post);
```

`result.Notifications` holds anything you should know about how the post was sent, eg. that an image was left out:

```csharp
foreach (var notification in result.Notifications)
{
    Console.WriteLine($"{notification.Severity}: {notification.Message}");
}
```

In the example above, configuration is provided in the `env` dictionary. It could also have come from environment variables. `ConnectionFactory.CreateConnections` creates a connection for every account listed in the `PRESENCE_ACCOUNTS` variable. The variables can include `PRESENCE_CONFIG_JSON`. It throws an `ArgumentException` if any account isn't set up correctly.

```csharp
var env = Environment.GetEnvironmentVariables();
var connections = ConnectionFactory.CreateConnections(env);
```

To read JSON files too, combine them with `AccountSettings`:

```csharp
var settings = new AccountSettings(Environment.GetEnvironmentVariables(), jsonPaths: ["presence.json", "secrets.json"]);
var connections = ConnectionFactory.CreateConnections(settings.All);
```

Each object will need to be connected before it can be used:

```csharp
await connections.ElementAt(0).ConnectAsync();
```

## Post a thread

Give `PostAsync` a list of posts to send them as a thread, each as a reply to the one before. See [Create a thread](create-thread.md) for how to make one.

```csharp
var thread = new ThreadBuilder(connection.Network)
    .WithRequest(new MarkdownFormatParser().ToRequest("First post\n\nSecond post\n\nThird post"))
    .Build()
    .Threads[connection.Network].Posts;

var results = await connection.PostAsync(thread);
```

A [Discord forum](networks/setup-discord.md#post-to-a-forum) needs a title for each thread. `ThreadBuilder` gives the first post one. If you create that post yourself, set its `Title`.

### If a thread stops part way

If a post can't be sent, `PostAsync` throws a `ThreadPostingException`. Its `Posted` property lists the posts that were sent before that. Sending the whole thread again would repeat them, so you could delete them:

```csharp
try
{
    await connection.PostAsync(thread);
}
catch (ThreadPostingException e)
{
    Console.WriteLine(e.Message);
    foreach (var sent in e.Posted)
    {
        await connection.DeletePostAsync(sent);
    }
}
```

Or, inside the `catch`, send only the rest:

```csharp
var last = e.Posted.LastOrDefault();
foreach (var post in thread.Skip(e.Posted.Count))
{
    last = await connection.PostAsync(post, last);
}
```

NB. `SlackWebhook` can't delete posts, but [`Slack`](networks/setup-slack.md) can. If the connection failed while a post was being sent, that post may have arrived without being listed.

### Stop posting

The async methods accept a `CancellationToken`. This example stops if the thread takes more than a minute:

```csharp
using var cancellation = new CancellationTokenSource(TimeSpan.FromMinutes(1));
var results = await connection.PostAsync(thread, cancellation.Token);
```

A post that's already being sent is finished first. `PostAsync` then throws a `ThreadPostingException`, as above. If it was waiting to send a post again after a failure, the message says that the post may have arrived.
