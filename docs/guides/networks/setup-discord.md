# Set up a `Discord` network

`DiscordWebhook` posts to one text channel in a Discord server, through a webhook. There's no app to register, and no bot to run.

## Create a webhook

You need the **Manage Webhooks** permission in the Discord server. If you made the server, you have it.

1. Open **Server Settings > Integrations > Webhooks**, and choose **New Webhook**.
2. Open the new webhook. Give it a name, which is shown as the author of your posts, and pick its channel. It has to be a text channel, not a forum.
3. Choose **Copy Webhook URL**, and save your changes.

> **Keep the URL secret.** Anyone who has it can post to the channel. If it leaks, delete the webhook and create another.

## Network credentials

| Credential type      | Req      | Value                               |
| -------------------- | -------- | ----------------------------------- |
| `IncomingWebhookUrl` | Required | The webhook URL copied from Discord |

The Network part of each configuration key is always: `DiscordWebhook`

eg. For an account with the prefix `NEWS`, in the format of a `.env` configuration file:

```env
PRESENCE_ACCOUNTS="NEWS"
NEWS_DiscordWebhook_IncomingWebhookUrl="https://discord.com/api/webhooks/<id>/<token>"
```

Then format and post a thread:

```bash
Presence.SocialFormat.Console -f thread.md -n DiscordWebhook | Presence.Posting.Console -e .env
```

For more examples, see: [Network specific configuration](../network-specifics.md)

## How your posts look

- **Links and formatting** work as in Discord: `[the guide](https://example.com)` is a link, and `**bold**` is bold. If a link's text is itself a web address, Discord can't link it, so your post shows the address that it leads to instead.
- **Hashtags** are ordinary text, as Discord doesn't have them.
- **Mentions** never notify anyone. `@everyone` is only text.
- **Images** are attached with their descriptions, up to 10 in each post. They can be files on your computer, or on the web.
- **Long threads** continue as separate messages, numbered `/1`, `/2` and so on. A webhook can't reply to a message ([#73](https://github.com/instantiator/presence/issues/73)).

For limits, see: [Network constraints](../network-constraints.md)
