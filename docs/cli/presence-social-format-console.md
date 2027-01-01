# The formatting tool: `Presence.SocialFormat.Console`

This turns your text into a thread for each social network, divided into posts that fit. To post it, pass it to [the posting tool](presence-posting-console.md).

New to the tools? Start with [the command line tools](command-line-tools.md).

## Options

Only `--networks` is required. To check settings and input without formatting anything, put [`validate`](command-line-tools.md#check-first-with-validate) before the options. Then nothing is.

| Option | What it does | If it's not given | Example |
| ------ | ------------ | ----------------- | ------- |
| `-n`, `--networks` | The [networks](#networks) to format for, separated by commas | **Required** | `-n Mastodon,Slack` |
| `-f`, `--input-file` | The file to format | Reads `stdin` | `-f thread.md` |
| `-i`, `--input-format` | The [format of the input](#input): `MD` or `JSON` | Decided by the end of the file's name: `.md` or `.json`. **Required** for other files, and for `stdin`. | `-i MD` |
| `-t`, `--title` | A title, for networks that need one, such as a Discord forum | Comes from [the input](../guides/create-with-markdown.md#titles) | `-t "Version 2 is out"` |
| `-o`, `--output-format` | The [format of the output](#output): `JSON`, `MD` or `HR` | `JSON` | `-o HR` |
| `--json-path` | Settings, from a [JSON file](../guides/configuration.md). Can be repeated. | | `--json-path presence.json` |
| `-j`, `--json-config` | Settings, [as JSON](../guides/configuration.md#ways-to-give-configuration). Can be repeated. | | `-j '{ "NEWS": { "Mastodon": { "MaxLength": 5000 } } }'` |
| `--json-parameter` | [One setting](../guides/configuration.md#ways-to-give-configuration). Can be repeated. | | `--json-parameter '$.NEWS.Mastodon.MaxLength: 5000'` |
| `-e`, `--env-file` | Settings, from a [file of variables](../guides/configuration.md#variables-and-env-files) | | `-e .env` |
| `--help` | Prints the options | | `--help` |
| `--version` | Prints the tool's version | | `--version` |

You don't need any settings to format a thread. Three of them change how it's divided: an account with its own [`MaxLength`](../guides/configuration.md#maxlength), [`TagsOnAllPosts`](../guides/configuration.md#tagsonallposts) or [`PostNumbers`](../guides/configuration.md#postnumbers) gets a thread of its own, as well as the usual one for its network. You can also give settings [with variables](../guides/configuration.md#variables-and-env-files). [Configuration](../guides/configuration.md) describes each setting, and [which wins](../guides/configuration.md#which-value-wins) if you give it twice.

## Networks

Use these names. Capital letters don't matter. Put commas between them, without spaces, and give each only once.

| Name | Where it posts |
| ---- | -------------- |
| `AT` | Bluesky, and other AT networks |
| `Mastodon` | Any Mastodon server |
| `DiscordWebhook` | A Discord channel or forum |
| `Slack` | A Slack channel, through an app |
| `SlackWebhook` | A Slack channel, through a webhook |
| `Console` | Nowhere. The posting tool prints the thread, so you can test it. |

See also: [what each network supports](../index.md#network-support), and [its limits](../guides/network-constraints.md)

## Input

- `MD` is [simple markdown](../guides/create-with-markdown.md). Use this to write threads yourself.
- `JSON` suits threads that come from another program. Its parts are described in [`ThreadCompositionRequest`](https://github.com/instantiator/presence/blob/main/Presence.SocialFormat.Lib/DTO/ThreadCompositionRequest.cs) and [Snippets](../guides/create-thread.md#snippets).

This JSON makes a thread of two posts, with a link and a tag:

```json
{
  "title": "Version 2 is out",
  "message": [
    { "text": "Version 2 is out! Read" },
    { "text": "what's new", "snippetType": "link", "reference": "https://instantiator.dev/presence" },
    { "snippetType": "break" },
    { "text": "Thanks to everyone who helped." }
  ],
  "tags": [{ "text": "#Presence", "snippetType": "tag" }]
}
```

With `MD`, the tool [checks your links](../guides/create-with-markdown.md#broken-links) before it formats the thread. With `JSON`, it doesn't.

## Output

| Format | Use it to |
| ------ | --------- |
| `JSON` | Post the thread. It's the only format that the posting tool can read. It includes [any settings](../guides/configuration.md#settings-go-with-the-thread) that the posting tool needs, but never credentials. |
| `HR` | Read the thread yourself. HR is short for "human readable". |
| `MD` | Put the thread in a markdown document |

The exit code is `0` if there's a thread for every network, otherwise `1`.

If a thread can't be made for one of the networks, `stderr` says why. The others are still printed, but the posting tool won't post any of them.

## Examples

These use this file, `thread.md`:

```markdown
Hello from Presence! This is my first thread.

A gap between paragraphs starts a new post. #Presence
```

### See how a thread will look

```bash
Presence.SocialFormat.Console -f thread.md -n Console,Mastodon -o HR
```

```text
Network: Console ✅
---
 ⏩ 1. Hello from Presence! This is my first thread.
#Presence
   ---
 ⏩ 2. A gap between paragraphs starts a new post.
#Presence

Network: Mastodon ✅
---
 ⏩ 1. Hello from Presence! This is my first thread.

#Presence
   ---
 ⏩ 2. A gap between paragraphs starts a new post.
```

### Format text without a file

`-i` is required here, as there's no file name to go by:

```bash
echo "Hello from Presence" | Presence.SocialFormat.Console -i MD -n AT -o HR
```
