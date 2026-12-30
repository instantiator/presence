# Set up a `Discord` network

`DiscordWebhook` posts to one channel in a Discord server, through a webhook. There's no app to register, and no bot to run.

## Create a webhook

You need the **Manage Webhooks** permission in the Discord server. If you made the server, you have it.

1. Open **Server Settings > Integrations > Webhooks**, and choose **New Webhook**.
2. Open the new webhook. Give it a name, which is shown as the author of your posts, and pick its channel. It can be a text channel or a [forum](#post-to-a-forum).
3. Choose **Copy Webhook URL**, and save your changes.

> **Keep the URL secret.** Anyone who has it can post to the channel. If it leaks, delete the webhook and create another.

## Network credentials

| Credential type      | Req      | Value                               |
| -------------------- | -------- | ----------------------------------- |
| `IncomingWebhookUrl` | Required | The webhook URL copied from Discord |
| `Forum`              | Optional | [Whether the channel is a forum](#say-that-its-a-forum): `true` or `false` |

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
- **Long threads** in a text channel continue as separate messages, numbered `/1`, `/2` and so on. A webhook can't reply to a message ([#73](https://github.com/instantiator/presence/issues/73)). In a forum, they stay together in one forum post.

## Post to a forum

Use a webhook that belongs to the forum. Presence finds out that it's a forum by itself.

Each thread that you send starts one forum post, with a title. The rest of the thread goes inside it:

```text
Forum: #announcements
└─ Version 2 is out             (the title)
   ├─ We've been working... /1
   ├─ It's faster, and... /2
   └─ Read the guide... /3
```

If the forum requires a tag on every post, Discord refuses posts from Presence. Turn that off in the forum's settings.

### Give it a title

Write the title at the top of your markdown:

```markdown
---
title: Version 2 is out
---

We've been working on this for months.
```

There are [other ways to give a title](../create-with-markdown.md#titles). Without one, it's the first sentence. A title of more than 100 characters is cut short, and ends with `…`.

### Say that it's a forum

You don't need to, but it saves a request to Discord for each thread. Otherwise, Presence first sends the thread without a title, and sends it again with one if Discord says that it's a forum. Nothing is posted twice.

```env
NEWS_DiscordWebhook_Forum="true"
```

If the setting is wrong, nothing is posted, and the error names the setting.

### Delete a forum post

Presence can delete the messages in a forum post. To delete one later, keep its `thread_id` as well as its `id`. Both are in the posting tool's summary. A webhook can't delete the forum post itself, so do that in Discord.

For limits, see: [Network constraints](../network-constraints.md)
