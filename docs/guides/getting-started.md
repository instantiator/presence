# Post your first thread

This takes about 10 minutes. You'll install the tools, try out a thread on your own computer, and then post it to a Discord channel.

Discord needs the least setting up: one address to copy, and no app to register. The steps for [other networks](configuration.md#credentials) are similar.

You need a [Discord](https://discord.com) account, and a server where you can manage webhooks. To make a private one to practise in, choose **Add a Server** (the **+** in Discord's list of servers), then **Create My Own**.

## 1. Install the tools

On macOS or Linux, with [Homebrew](https://brew.sh/):

```bash
brew install instantiator/presence/presence-cli
```

Or see the [other ways to install them](../cli/install-cli-tools.md), including for Windows.

Check that you have version 0.4.0 or later:

```bash
Presence.Posting.Console --version
```

## 2. Write a thread

Make a new folder, and open a terminal in it. Save this as `thread.md`:

```markdown
Hello from Presence! This is my first thread.

A gap between paragraphs starts a new post. #Presence
```

## 3. Try it out

The `Console` network prints posts, instead of sending them. To use it, save this as `try.json`:

```json
{
  "TEST": {
    "Console": { "PrintPrefix": "test>" }
  }
}
```

`TEST` is a name for the account. You can choose any name.

Now format the thread, and pass it to the posting tool:

```bash
Presence.SocialFormat.Console -f thread.md -n Console | Presence.Posting.Console --json-path try.json
```

You should see your two posts, each with its number and the tag:

```text
test> Connected: TEST
test> (3f2b...): 1. Hello from Presence! This is my first thread.
#Presence
test> (9c41...): (reply to: 3f2b...) 2. A gap between paragraphs starts a new post.
#Presence
```

After that is a summary, with `"FullSuccess": true`.

Each network formats threads in its own way. To see how this one will look on Discord, without sending it:

```bash
Presence.SocialFormat.Console -f thread.md -n DiscordWebhook -o HR
```

```text
Network: DiscordWebhook ✅
---
 ⏩ Hello from Presence! This is my first thread. /1 #Presence
   ---
 ⏩ A gap between paragraphs starts a new post. /2
```

## 4. Get a webhook from Discord

A webhook is an address that Presence can send posts to. In Discord:

1. Open **Server Settings > Integrations > Webhooks**, and choose **New Webhook**.
2. Open the new webhook, and pick a channel for it.
3. Choose **Copy Webhook URL**, and save your changes.

## 5. Save it, and keep it secret

Anyone who has the address can post to your channel. So keep it in a file of its own, `secrets.json`, with your address in place of this one:

```json
{
  "NEWS": {
    "DiscordWebhook": { "IncomingWebhookUrl": "https://discord.com/api/webhooks/<id>/<token>" }
  }
}
```

If this folder is in a Git repository, tell Git to ignore the file **before** you commit anything:

```bash
echo "secrets.json" >> .gitignore
git check-ignore secrets.json
```

The second command prints `secrets.json` if Git will ignore it.

If the address ever gets out, delete the webhook in Discord, and make another.

## 6. Post it

```bash
Presence.SocialFormat.Console -f thread.md -n DiscordWebhook | Presence.Posting.Console --json-path secrets.json
```

Look in your channel: both posts are there. The summary has a link to each.

If something went wrong, see [what common errors mean](configuration.md#what-common-errors-mean).

## What next?

- [Write threads](create-with-markdown.md) with links, images and titles
- [Set up another network](configuration.md#start-from-an-example), by filling in an example
- [Find out what else the tools can do](../cli/command-line-tools.md)
- [Configure Presence](configuration.md): add accounts, or change how posts look
- [Post from GitHub Actions](../gha/format-and-post-with-gha.md)
