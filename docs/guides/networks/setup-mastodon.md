# Set up a `Mastodon` network

`Mastodon` posts to your account on any Mastodon server, eg. [mastodon.social](https://mastodon.social).

## Create an access token

On the server where you sign in:

1. Open **Preferences > Development**, and choose **New application**.
2. Give it a name, eg. `Presence`.
3. Choose its permissions: leave `profile` ticked, and also tick `write:media` and `write:statuses`. It needs no others.
4. Submit it, then open the application you made, and copy **Your access token**.

> **Keep the token secret.** Anyone who has it can post as you. If it leaks, open the application again and choose **Regenerate access token**.

If you change the permissions later, the token changes too, so copy it again.

On a server older than Mastodon 4.3, there's no `profile` permission. Tick `read:accounts` instead.

## Configure it

Save this as `secrets.json`, with your own values:

```json
{
  "NEWS": {
    "Mastodon": {
      "Server": "mastodon.social",
      "AccessToken": "<your access token>"
    }
  }
}
```

Or start from [an example with every setting](https://github.com/instantiator/presence/blob/main/config/mastodon.example.json). See [how to use it](../configuration.md#start-from-an-example).

`Server` is where you sign in, which can differ from the end of your account name. If you sign in at `social.example.com` as `@me@example.com`, use `social.example.com`.

Then format and post a thread:

```bash
Presence.SocialFormat.Console -f thread.md -n Mastodon | Presence.Posting.Console --json-path secrets.json
```

For every setting, see: [Configuration](../configuration.md)

## How your posts look

Mastodon posts are plain text, so each link shows its address after its text, and hashtags go on a line of their own. For example, `Read the [guide](https://instantiator.dev/presence). #Presence` becomes:

```text
Read the guide (https://instantiator.dev/presence).

#Presence
```

- **Who sees them** is your account's own choice, unless you set [`Visibility`](../configuration.md#visibility).
- **Mentions are real.** If your text includes someone's account name, eg. `@someone@example.com`, Mastodon tells them.
- **Hashtags** can hold letters, numbers and `_`, but not only numbers. Mastodon ends a hashtag at anything else, so `#my-tag` links to `#my`. Presence still sends the post, but [warns you](../../cli/presence-posting-console.md#warnings). To keep the whole tag, write `#my_tag` or `#MyTag`.

For limits, see: [Network constraints](../network-constraints.md)

## Images on `Mastodon`

Each image can usually be up to 16 MB, but your server may have its own limits.

If your server refuses an image, that's an error, and the thread stops there. To post the rest without it, set [`IfImageRefused`](../configuration.md#ifimagerefused) to `skip`.

## If the connection fails

If the connection drops while Presence is sending a post, or your server has a brief problem, Presence tries twice more, 5 seconds apart. Mastodon recognises a post that it already has, so it won't appear twice.

If that doesn't work, the error says that it's unclear whether the post was sent. Check your account before you send it again.
