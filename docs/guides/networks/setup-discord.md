# Set up a `Discord` network

`DiscordWebhook` posts to one channel in a Discord server, through a webhook. There's no app to register, and no bot to run.

## Create a webhook

You need the **Manage Webhooks** permission in the Discord server. If you made the server, you have it.

1. Open **Server Settings > Integrations > Webhooks**, and choose **New Webhook**.
2. Open the new webhook. Give it a name, which is shown as the author of your posts, and pick its channel. It can be a text channel or a [forum](#post-to-a-forum).
3. Choose **Copy Webhook URL**, and save your changes.

> **Keep the URL secret.** Anyone who has it can post to the channel. If it leaks, delete the webhook and create another.

## Configure it

Save this as `secrets.json`, with your own address:

```json
{
  "NEWS": {
    "DiscordWebhook": { "IncomingWebhookUrl": "https://discord.com/api/webhooks/<id>/<token>" }
  }
}
```

Or start from [an example with every setting](https://github.com/instantiator/presence/blob/main/config/discordwebhook.example.json). See [how to use it](../configuration.md#start-from-an-example).

Then format and post a thread:

```bash
Presence.SocialFormat.Console -f thread.md -n DiscordWebhook | Presence.Posting.Console --json-path secrets.json
```

To post without notifying anyone, set [`Silent`](../configuration.md#silent). For every setting, see: [Configuration](../configuration.md)

## How your posts look

- **Links and formatting** work as in Discord: `[the guide](https://example.com)` is a link, and `**bold**` is bold. If a link's text is itself a web address, Discord can't link it, so your post shows the address that it leads to instead.
- **Hashtags** are ordinary text, as Discord doesn't have them.
- **Mentions** never notify anyone. `@everyone` is only text.
- **Images** are attached with their descriptions, up to 10 in each post. They can be files on your computer, or on the web. See [their limits](#images-on-discord).
- **Long threads** in a text channel continue as separate messages, numbered `/1`, `/2` and so on. To leave the numbers out, set [`PostNumbers`](../configuration.md#postnumbers) to `false`. A webhook can't reply to a message ([#73](https://github.com/instantiator/presence/issues/73)). In a forum, they stay together in one forum post.

## Images on `Discord`

Each image can be up to 20 MB, or more if the server has been boosted. A whole post can be up to 25 MB.

If Discord refuses a post's images, that's an error, and the thread stops there. To post the rest without them, set [`IfImageRefused`](../configuration.md#ifimagerefused) to `skip`. Discord may not say which image was the problem, so all of that post's images are left out.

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

```json
{ "NEWS": { "DiscordWebhook": { "Forum": true } } }
```

If the setting is wrong, nothing is posted, and the error names the setting.

### Delete a forum post

Presence can delete the messages in a forum post. To delete one later, keep its `thread_id` as well as its `id`. Both are in the posting tool's summary. A webhook can't delete the forum post itself, so do that in Discord.

For limits, see: [Network constraints](../network-constraints.md)
