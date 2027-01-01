# Set up a `Console` network

The Console network is used to test threads by printing to your console instead of posting to a social network.

It needs one value: what to print before each post.

```json
{
  "TEST": {
    "Console": { "PrintPrefix": "test>" }
  }
}
```

Or start from [an example with every setting](https://github.com/instantiator/presence/blob/main/config/console.example.json). See [how to use it](../configuration.md#start-from-an-example).

To see it work, follow [Post your first thread](../getting-started.md#3-try-it-out).

For every setting, see: [Configuration](../configuration.md)
