# Post to a social network

`Presence.Posting.Lib` provides a `ConnectionFactory` class which can create and configure connections to each known social network.

Configuration for each network is required, and each will be different. For information about configuration for each network, see: [Network configuration specifics](./network-specifics.md)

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

In the example above, configuration is provided in the `env` dictionary. It could also have come from environment variables. `ConnectionFactory.CreateConnections` creates a connection for every account listed in the `PRESENCE_ACCOUNTS` variable. It throws an `ArgumentException` if any of them isn't set up correctly.

```csharp
var env = Environment.GetEnvironmentVariables();
var connections = ConnectionFactory.CreateConnections(env);
```

Each object will need to be connected before it can be used:

```csharp
await connections.ElementAt(0).ConnectAsync();
```
