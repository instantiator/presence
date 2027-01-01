# Set up an `AT` network

`AT` is the network type for BlueSky and similar social networks.

## Create an app password

In Bluesky, open **Settings > Privacy and Security > App Passwords**, and make one for Presence.

> **Keep it secret.** Anyone who has it can post as you. If it leaks, delete it there and create another.

## Configure it

Save this as `secrets.json`, with your own values:

```json
{
  "NEWS": {
    "AT": {
      "AccountName": "someone.bsky.social",
      "AppPassword": "<the app password>"
    }
  }
}
```

Or start from [an example with every setting](https://github.com/instantiator/presence/blob/main/config/at.example.json). See [how to use it](../configuration.md#start-from-an-example).

If your account isn't on `bsky.social`, add `Server`. Give its name, eg. `pds.example.com`, or its address, eg. `https://pds.example.com`. It must support `https`.

Then format and post a thread:

```bash
Presence.SocialFormat.Console -f thread.md -n AT | Presence.Posting.Console --json-path secrets.json
```

For every setting, see: [Configuration](../configuration.md). For limits, see: [Network constraints](../network-constraints.md)
