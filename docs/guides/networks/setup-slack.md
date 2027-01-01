# Set up a `Slack` network

There are two ways to post to a Slack channel. Each has its own name in Presence.

## Which should I use?

Use `SlackWebhook` if you only post text, or images that are already on the web. Otherwise, use `Slack`.

| | `SlackWebhook` | `Slack` |
| - | - | - |
| What it uses | An incoming webhook | A Slack app |
| Settings | 1: the webhook's address | 2: a token and a channel |
| Images on the web | Yes | Yes |
| Images on your computer | No | **Yes** |
| Later posts in a thread | Separate messages in the channel | **Replies to the first** |
| A link to each post | No | **Yes** |
| Delete a post, and its images | No | **Yes** (from the library) |
| A wrong credential is found | When posting | **When connecting**, before anything is posted |

## Set up `Slack`

### Create the app

1. Open [this link][create-app], which fills in the app's name and permissions for you. Pick a workspace, and choose **Create**.
2. Choose **Install to Workspace**, and allow it. In some workspaces, an administrator has to approve it.
3. Open **OAuth & Permissions**, and copy the **Bot User OAuth Token**. It starts with `xoxb-`.
4. If you'll post to a private channel, type `/invite @Presence` in that channel. The app can post in any public channel without this.

> **Keep the token secret.** Anyone who has it can post in any public channel of the workspace, and in any private channel that the app was invited to. They can also delete the app's posts, and upload files. If it leaks, revoke it in **OAuth & Permissions**, then reinstall the app to get another.

### Configure the app

Save this as `secrets.json`, with your own values:

```json
{
  "NEWS": {
    "Slack": {
      "BotToken": "xoxb-<the rest of the token>",
      "Channel": "announcements"
    }
  }
}
```

Or start from [an example with every setting](https://github.com/instantiator/presence/blob/main/config/slack.example.json). See [how to use it](../configuration.md#start-from-an-example).

For a private channel, use its ID, eg. `C0123456789`. To find it, open the channel, and select its name at the top. The ID is at the bottom of the **About** tab.

Then format and post a thread:

```bash
Presence.SocialFormat.Console -f thread.md -n Slack | Presence.Posting.Console --json-path secrets.json
```

### Images on `Slack`

Images are shown below the text of a post. Each must be a PNG, JPEG or GIF, on your computer or on the web, with up to 2,000 characters of alt text. Presence uploads them to Slack, which takes a second or two to process them, so these posts are a little slower.

If Slack refuses an image, that's an error, and the thread stops there. To post the rest without it, set [`IfImageRefused`](../configuration.md#ifimagerefused) to `skip`.

If you delete a post from the library, Presence also deletes its images from Slack's storage. If it can't delete them all, you'll get an error that says so. Delete the post again to try them again.

To delete a post later, keep the `channel`, `ts` and `files` values from its `NetworkReferences`. `files` has the IDs of its images:

```csharp
await connection.DeletePostAsync(new SlackPostReference(channel, ts, files: files));
```

Without `files`, only the message is deleted, and its images stay in Slack's storage.

Keep each post's values together. If Slack can't find the message, Presence still deletes the images in `files`, as an earlier try may have left them.

## Set up `SlackWebhook`

### Create the webhook

An incoming webhook is an address that Presence can use to post to one channel. See: <https://api.slack.com/messaging/webhooks>

1. Create a new app: <https://api.slack.com/apps/new>

   - Set it up from scratch
   - Give it a name
   - Pick a workspace for it

2. Enable **Incoming webhooks**

   - Select the **Incoming webhooks** section
   - Enable the **Activate incoming webhooks** option

3. Add a webhook for your workspace

   - Click **Add New Webhook to Workspace**
   - Pick a channel the webhook can be used to post into
   - Click **Allow**

There's now a new URL listed in the **Incoming webhooks** section, which you can copy and use as a part of your configuration.

> **Keep the URL secret.** Anyone who has it can post to the channel.

### Configure the webhook

Save this as `secrets.json`, with your own address:

```json
{
  "NEWS": {
    "SlackWebhook": { "IncomingWebhookUrl": "https://hooks.slack.com/services/<the rest of the address>" }
  }
}
```

Or start from [an example with every setting](https://github.com/instantiator/presence/blob/main/config/slackwebhook.example.json). See [how to use it](../configuration.md#start-from-an-example).

Then format and post a thread, as for `Slack`, but with `-n SlackWebhook`.

### Images on `SlackWebhook`

Images are shown below the text of a post. Each must be a PNG, JPEG or GIF that anyone can reach on the web.

- A local image, eg. `file:logo.png`, is left out with a warning, as a webhook can't upload files. The rest of the post is still sent. If there's nothing else in the post, that's an error, and the thread stops there.
- If Slack can't show an image, eg. because its address is wrong, it refuses the whole post. That's an error, and the thread stops there. To post the rest without its images, set [`IfImageRefused`](../configuration.md#ifimagerefused) to `skip`.

## Move from a webhook to an app

You can keep the Slack app that your webhook belongs to:

1. Open the app at <https://api.slack.com/apps>. In **OAuth & Permissions**, add these bot token scopes: `chat:write`, `chat:write.public` and `files:write`.
2. Reinstall the app to the workspace, and copy its **Bot User OAuth Token**.
3. If the channel is private, invite the app to it.
4. Replace the `SlackWebhook` setting with the two `Slack` settings.
5. Format your threads for `Slack` instead of `SlackWebhook`.

For every setting, see: [Configuration](../configuration.md). For limits, see: [Network constraints](../network-constraints.md).

[create-app]: https://api.slack.com/apps?new_app=1&manifest_json=%7B%22display_information%22%3A%7B%22name%22%3A%22Presence%22%7D%2C%22features%22%3A%7B%22bot_user%22%3A%7B%22display_name%22%3A%22Presence%22%7D%7D%2C%22oauth_config%22%3A%7B%22scopes%22%3A%7B%22bot%22%3A%5B%22chat%3Awrite%22%2C%22chat%3Awrite.public%22%2C%22files%3Awrite%22%5D%7D%7D%7D
