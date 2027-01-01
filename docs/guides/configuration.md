# Configuration

Configuration tells Presence which accounts to post to, how to sign in to them, and how you'd like your posts to look.

New to Presence? [Post your first thread](getting-started.md) first. This guide is for version 0.4.0 or later of the tools.

- [The simplest example](#the-simplest-example)
- [Start from an example](#start-from-an-example)
- [Keep settings and secrets apart](#keep-settings-and-secrets-apart)
- [Which value wins](#which-value-wins)
- [Settings](#settings)
- [Credentials](#credentials)
- [Ways to give configuration](#ways-to-give-configuration)
- [Check a file](#check-a-file)
- [What common errors mean](#what-common-errors-mean)

## The simplest example

Configuration is JSON, with three levels: **an account, then a network, then its settings.** Save this as `try.json`:

```json
{
  "TEST": {
    "Console": { "PrintPrefix": "test>" }
  }
}
```

- `TEST` is your own name for the account. Use any name, but keep to letters, numbers and `_`.
- `Console` is the network. This one prints posts instead of sending them.
- `PrintPrefix` is a setting: what to print before each post.

Try it:

```bash
echo "Hello" | Presence.SocialFormat.Console -i MD -n Console | Presence.Posting.Console --json-path try.json
```

It prints this, and then a summary:

```text
test> Connected: TEST
test> (3f2b...): Hello
```

## Start from an example

There's an example for each network, with every setting that it has:

| Network | Example |
| ------- | ------- |
| `AT` (Bluesky) | [`at.example.json`](https://github.com/instantiator/presence/blob/main/config/at.example.json) |
| `Mastodon` | [`mastodon.example.json`](https://github.com/instantiator/presence/blob/main/config/mastodon.example.json) |
| `DiscordWebhook` | [`discordwebhook.example.json`](https://github.com/instantiator/presence/blob/main/config/discordwebhook.example.json) |
| `Slack` | [`slack.example.json`](https://github.com/instantiator/presence/blob/main/config/slack.example.json) |
| `SlackWebhook` | [`slackwebhook.example.json`](https://github.com/instantiator/presence/blob/main/config/slackwebhook.example.json) |
| `Console` | [`console.example.json`](https://github.com/instantiator/presence/blob/main/config/console.example.json) |

1. Save a copy, eg. as `mastodon.json`. Open the link and download it, or use this:

   ```bash
   curl -fsSL -o mastodon.json https://raw.githubusercontent.com/instantiator/presence/main/config/mastodon.example.json
   ```

2. Replace each value in `<` and `>` with your own. [Credentials](#credentials) says what each one is, and how to get it.
3. Give the file to both tools:

   ```bash
   Presence.SocialFormat.Console -f thread.md -n Mastodon --json-path mastodon.json \
     | Presence.Posting.Console --json-path mastodon.json
   ```

   The formatting tool needs it for settings such as `MaxLength`. It never passes on your credentials.

Your copy has secrets in it, so keep it out of Git. If you cloned the Presence repository, put it in `config/`, where Git ignores everything but the examples.

The [other settings](#settings) already have their usual values, so you can change them, remove them or leave them alone. `Visibility` and `Forum` are [blank](#leave-a-value-blank-or-clear-it), which counts as not given.

If you use your copy along with another file, first remove the settings that you don't need from it. Otherwise, its usual values can [override](#which-value-wins) those in the other file. Blanks never do.

## Keep settings and secrets apart

Settings can be in as many files as you like. Use one for settings, which you can share, and another for secrets, which you never do.

In this example, Sam posts to two Mastodon accounts and a Discord channel. `presence.json` has the settings:

```json
{
  "$schema": "https://instantiator.dev/presence/presence.schema.json",
  "NEWS": {
    "Mastodon": { "Server": "big.example", "MaxLength": 5000 }
  },
  "CLUB": {
    "Mastodon": { "Server": "mastodon.social", "Visibility": "quiet-public" }
  },
  "TEAM": {
    "DiscordWebhook": { "Silent": true }
  }
}
```

`secrets.json` has the rest:

```json
{
  "$schema": "https://instantiator.dev/presence/presence.schema.json",
  "NEWS": {
    "Mastodon": { "AccessToken": "<the token for NEWS>" }
  },
  "CLUB": {
    "Mastodon": { "AccessToken": "<the token for CLUB>" }
  },
  "TEAM": {
    "DiscordWebhook": { "IncomingWebhookUrl": "https://discord.com/api/webhooks/<id>/<token>" }
  }
}
```

Give the settings to both tools, and the secrets only to the posting tool:

```bash
Presence.SocialFormat.Console -f thread.md -n Mastodon,DiscordWebhook --json-path presence.json \
  | Presence.Posting.Console --json-path presence.json --json-path secrets.json
```

The files are combined, so each account has what's in both:

| Account | What happens |
| ------- | ------------ |
| `NEWS` | Posts of up to 5,000 characters, as its server allows those |
| `CLUB` | Posts of up to 500 characters, as usual, that are left out of public timelines |
| `TEAM` | Discord messages that don't notify anyone |

To keep `secrets.json` out of Git, add its name to `.gitignore` before you commit anything.

`$schema` is optional. It lets [your editor check the file](#check-a-file).

### All in one file

This is the same kind of file, with every network in it, and every setting that each can have. You'll only need some of these.

```json
{
  "$schema": "https://instantiator.dev/presence/presence.schema.json",
  "PRESENCE_ACCOUNTS": "NEWS,TEAM",
  "NEWS": {
    "AT": {
      "AccountName": "someone.bsky.social",
      "AppPassword": "<an app password>",
      "Server": "bsky.social",
      "MaxLength": 300,
      "TagsOnAllPosts": false,
      "PostNumbers": true,
      "IfImageRefused": "stop"
    },
    "Mastodon": {
      "Server": "mastodon.social",
      "AccessToken": "<an access token>",
      "MaxLength": 500,
      "TagsOnAllPosts": false,
      "PostNumbers": true,
      "Visibility": "public",
      "IfImageRefused": "stop"
    }
  },
  "TEAM": {
    "DiscordWebhook": {
      "IncomingWebhookUrl": "https://discord.com/api/webhooks/<id>/<token>",
      "MaxLength": 2000,
      "TagsOnAllPosts": false,
      "PostNumbers": true,
      "Silent": false,
      "Forum": false,
      "IfImageRefused": "stop"
    },
    "Slack": {
      "BotToken": "xoxb-<the rest of the token>",
      "Channel": "announcements",
      "MaxLength": 4000,
      "TagsOnAllPosts": false,
      "PostNumbers": true,
      "IfImageRefused": "skip"
    },
    "SlackWebhook": {
      "IncomingWebhookUrl": "https://hooks.slack.com/services/<the rest of the address>",
      "MaxLength": 4000,
      "TagsOnAllPosts": false,
      "PostNumbers": true,
      "IfImageRefused": "stop"
    }
  },
  "TEST": {
    "Console": {
      "PrintPrefix": "test>",
      "MaxLength": 100,
      "TagsOnAllPosts": true,
      "PostNumbers": true,
      "IfImageRefused": "stop"
    }
  }
}
```

`PRESENCE_ACCOUNTS` lists the accounts to post to, so this leaves out `TEST`, and the posting tool warns you about that. Without it, every account in the JSON is used.

## Which value wins

If a setting is given in more than one place, the last of these wins:

1. **JSON:** the `PRESENCE_CONFIG_JSON` variable, then each `--json-path`, then each `--json-config`
2. **An `.env` file:** `-e` / `--env-file`
3. **Variables,** eg. `NEWS_Mastodon_MaxLength=500`
4. **Single values:** each `--json-parameter`

Among several of the same kind, later ones win. Each setting is decided by itself, so anything that a later source doesn't mention is kept.

For example, save this as `long.json`. It allows 300 characters in each post, where `Console` usually allows 100:

```json
{
  "TEST": {
    "Console": { "PrintPrefix": "test>", "MaxLength": 300 }
  }
}
```

Make a thread with 200 characters, and see how many posts it needs:

```bash
printf 'Ten chars %.0s' {1..20} > long.md
Presence.SocialFormat.Console -f long.md -n Console --json-path long.json | Presence.Posting.Console --json-path long.json
```

The summary says `"Posts": 1`. Now override that one setting:

```bash
Presence.SocialFormat.Console -f long.md -n Console --json-path long.json --json-parameter '$.TEST.Console.MaxLength: 60' \
  | Presence.Posting.Console --json-path long.json
```

It says `"Posts": 4`. The prefix is still `test>`, as only the length was overridden.

There's also a warning, which is expected here:

```text
Warning: TEST Console: MaxLength is 300 here, but the thread was formatted with 60. It only affects formatting, so to change it, give it to the formatting tool.
```

The posting tool has only `long.json`, so its length isn't the one that the thread was formatted with. The thread is still posted as it was formatted. To avoid the warning, give the same `--json-parameter` to both tools.

### Leave a value blank, or clear it

**A blank is ignored,** wherever it is. That's `""`, or only spaces. So these leave `NEWS` with the `Visibility` that an earlier source gave it:

- `{ "NEWS": { "Mastodon": { "Visibility": "" } } }` in a file
- `NEWS_Mastodon_Visibility=""` as a variable, eg. from a GitHub secret that isn't set

If every source leaves a required credential blank, there's an error that names it.

**`null` clears a value** that an earlier source gave, as if nobody had given it. If `presence.json` has `"Visibility": "followers"`, this file clears it when you give it after `presence.json`:

```json
{ "NEWS": { "Mastodon": { "Visibility": null } } }
```

So does this, which also clears one from a variable, or from the formatted thread:

```bash
--json-parameter '$.NEWS.Mastodon.Visibility: null'
```

What happens next is in [Settings](#settings), under "If it's not given". **Without `Visibility`, Mastodon uses the account's own preference, which may be public.** A later source can still set the value again.

Give the same `null` to both tools. Otherwise, the posting tool can still use a value from its own configuration.

Variables have no `null`. There, it's just a word.

### Settings go with the thread

The formatting tool passes on the settings that it used, so they still apply when the thread is posted. They win over the posting tool's own, except for its `--json-parameter`. So a post that was meant for followers can't become public because of a variable somewhere else.

Some settings only affect formatting, such as [`MaxLength`](#maxlength), [`TagsOnAllPosts`](#tagsonallposts) and [`PostNumbers`](#postnumbers). By the time a thread is posted, it's too late for them. So the posting tool warns you if its value isn't the one that the thread was formatted with, wherever it was given. The thread is still posted, as it was formatted. To avoid this, give the same settings to both tools.

**Credentials are never passed on,** as formatted threads are often saved or printed. Give those to the posting tool.

## Settings

All of these are optional.

| Setting | Networks | Values | If it's not given |
| ------- | -------- | ------ | ----------------- |
| [`MaxLength`](#maxlength) | All | A whole number | The network's usual limit |
| [`TagsOnAllPosts`](#tagsonallposts) | All | `true`, `false` | `true` for `Console`, otherwise `false` |
| [`PostNumbers`](#postnumbers) | All | `true`, `false` | `true` |
| [`Visibility`](#visibility) | `Mastodon` | `public`, `quiet-public`, `followers` | The account's own preference |
| [`Silent`](#silent) | `DiscordWebhook` | `true`, `false` | `false` |
| [`Forum`](#forum) | `DiscordWebhook` | `true`, `false` | Presence finds out |
| [`IfImageRefused`](#ifimagerefused) | All | `stop`, `skip` | `stop` |

Capital letters don't matter to the tools, in names or in these values. Numbers, `true` and `false` can be in quotes, or not.

### `MaxLength`

The most characters in one post. Presence continues longer text in the next post of the thread. **Give this to the formatting tool,** as it changes nothing when posting. The posting tool [warns you](#settings-go-with-the-thread) if it has a different value from the thread's, or if only it has one.

| Network | Usual limit | Can it be higher? |
| ------- | ----------- | ----------------- |
| `AT` | 300 | No |
| `Mastodon` | 500 | Yes, if your server allows longer posts |
| `DiscordWebhook` | 2,000 | No |
| `Slack`, `SlackWebhook` | 4,000 | No |
| `Console` | 100 | Yes |

An account with its own `MaxLength` gets a thread of its own. Other accounts on the same network still get the usual one.

```json
{ "NEWS": { "Mastodon": { "MaxLength": 5000 } } }
```

See also: [how each network counts characters](network-constraints.md)

### `TagsOnAllPosts`

Which posts of a thread have its [tags](create-with-markdown.md#tags):

- `true`: every post. Each then has less room for text, so a thread can need more posts.
- `false`: only the first post

**Give this to the formatting tool,** as it changes nothing when posting. The posting tool [warns you](#settings-go-with-the-thread) if it has a different value from the thread's, or if only it has one.

The usual value is `true` for `Console`, and `false` for every other network. An account with its own `TagsOnAllPosts` gets a thread of its own, as with `MaxLength`. You can use both together.

```json
{ "NEWS": { "Mastodon": { "TagsOnAllPosts": true } } }
```

### `PostNumbers`

Whether the posts of a thread are numbered:

- `true`: yes, as usual. `AT`, `Mastodon` and `Console` put the number before the text, eg. `1.`, and the others put it after, eg. `/1`.
- `false`: no. Each post then has a little more room for text.

A single post is never numbered.

**Give this to the formatting tool,** as it changes nothing when posting. The posting tool [warns you](#settings-go-with-the-thread) if it has a different value from the thread's, or if only it has one.

An account with its own `PostNumbers` gets a thread of its own, as with `MaxLength`. You can use it together with `MaxLength` and `TagsOnAllPosts`.

```json
{ "NEWS": { "Mastodon": { "PostNumbers": false } } }
```

### `Visibility`

Who can see your posts on Mastodon. The names are those that Mastodon shows:

- `public`: everyone
- `quiet-public`: everyone, but posts are left out of public timelines and trends
- `followers`: only your followers, and anyone you mention

```json
{ "CLUB": { "Mastodon": { "Visibility": "followers" } } }
```

### `Silent`

`true` posts to Discord without notifying people who follow every message in the channel.

```json
{ "TEAM": { "DiscordWebhook": { "Silent": true } } }
```

### `Forum`

Whether the webhook belongs to [a Discord forum](networks/setup-discord.md#post-to-a-forum). You don't need this, but it saves a request for each thread. If it's wrong, nothing is posted, and the error says so.

```json
{ "TEAM": { "DiscordWebhook": { "Forum": true } } }
```

### `IfImageRefused`

What to do if the network refuses an image, eg. because it's too big:

- `stop`: nothing more is posted, and there's an error
- `skip`: the post is sent without the image, and there's a warning that names it

```json
{ "TEAM": { "Slack": { "IfImageRefused": "skip" } } }
```

If the network refuses the whole post because of its images, `skip` leaves them all out, as the network may not say which was the problem.

These are always errors, even with `skip`:

- a post with nothing but images
- extra images in a post of their own, marked `(continued...)`, if none of them can be posted. The posts before it have been sent
- an image that can't be found or read
- a lost connection, as the post may have been sent, and sending it again could post it twice

`Console` accepts this setting, but never refuses an image.

## Credentials

What each network needs to sign in. Follow the link to find out how to get them.

**Keep the secret ones out of source control, and out of commands.**

| Network | Credential | Required? | Secret? | Value |
| ------- | ---------- | --------- | ------- | ----- |
| [`AT`](networks/setup-at.md) (Bluesky) | `AccountName` | Yes | | Your account's name, eg. `someone.bsky.social` |
| | `AppPassword` | Yes | **Secret** | An app password, not the one you sign in with |
| | `Server` | | | The server that hosts the account, if it isn't `bsky.social` |
| [`Mastodon`](networks/setup-mastodon.md) | `Server` | Yes | | The server where you sign in, eg. `mastodon.social` |
| | `AccessToken` | Yes | **Secret** | The access token of an application that you make on your server |
| [`DiscordWebhook`](networks/setup-discord.md) | `IncomingWebhookUrl` | Yes | **Secret** | The webhook's address, from Discord |
| [`Slack`](networks/setup-slack.md) | `BotToken` | Yes | **Secret** | The app's Bot User OAuth Token, which starts with `xoxb-` |
| | `Channel` | Yes | | The channel's name, eg. `announcements`. For a private channel, its ID, eg. `C0123456789` |
| [`SlackWebhook`](networks/setup-slack.md#set-up-slackwebhook) | `IncomingWebhookUrl` | Yes | **Secret** | The webhook's address, from Slack |
| [`Console`](networks/setup-console.md) | `PrintPrefix` | Yes | | What to print before each post |

"Required" means that the posting tool needs it, from any of its sources. The formatting tool needs no credentials.

An account can be on several networks. It needs the credentials for each.

## Ways to give configuration

Both tools have the same options for this. See also: [what else the tools have in common](../cli/command-line-tools.md#what-they-have-in-common)

| Option | What it takes | Repeat it? |
| ------ | ------------- | ---------- |
| `--json-path` | The path of a JSON file | Yes |
| `-j`, `--json-config` | JSON, in the same form as a file | Yes |
| `--json-parameter` | One setting: its path, a colon, and its value | Yes |
| `-e`, `--env-file` | The path of an `.env` file | No |

```bash
--json-path presence.json --json-path secrets.json
--json-config '{ "NEWS": { "Mastodon": { "MaxLength": 500 } } }'
--json-parameter '$.NEWS.Mastodon.MaxLength: 500'
--env-file .env
```

- **Never put a secret in `--json-config` or `--json-parameter`.** Other programs can see commands, and your shell keeps a history of them.
- The `$.` at the start of a path is optional. Names joined by dots are all that it understands, not the rest of JSONPath.

For GitHub Actions, see [Format and post a thread with GitHub Actions](../gha/format-and-post-with-gha.md#configuration-options).

### Variables and `.env` files

Every setting also has a long name, for variables: the account, the network and the setting, joined by `_`.

```env
PRESENCE_ACCOUNTS="NEWS,CLUB"
NEWS_Mastodon_Server="mastodon.social"
NEWS_Mastodon_AccessToken="<an access token>"
CLUB_Console_PrintPrefix="club>"
```

- **`PRESENCE_ACCOUNTS`** lists the accounts to use, separated by commas. You need it unless the accounts are in JSON. If you give both, it decides.
- **`PRESENCE_CONFIG_JSON`** can hold JSON, in the same form as a file. It can be in an `.env` file too.
- A blank variable [is ignored](#leave-a-value-blank-or-clear-it).

JSON can also have long names, eg. `{ "NEWS_Mastodon_Server": "mastodon.social" }`. That's how it was written before version 0.4.0. It still works, but the schema below doesn't cover it.

## Check a file

The tools check your configuration each time, before they use it. You can also check it by itself, or as you type.

### On the command line

Put [`validate`](../cli/command-line-tools.md#check-first-with-validate) before the posting tool's options:

```bash
Presence.Posting.Console validate --json-path presence.json --json-path secrets.json
```

This combines everything, as it would to post. Then it lists any mistakes, and anything that's missing. It doesn't use the network, so it can't tell if a network will accept your credentials, or if you left a placeholder from an example.

To check a file of settings without the credentials, use `Presence.SocialFormat.Console validate` in the same way.

### In VS Code

Put this line at the top of the file:

```json
{
  "$schema": "https://instantiator.dev/presence/presence.schema.json"
}
```

VS Code then underlines mistakes, suggests names, and describes each setting when you point at it. It may ask first if it can download the schema. Many other editors do the same. The tools ignore this line.

The [JSON schema](https://instantiator.dev/presence/presence.schema.json) makes this work. It finds names and values that aren't allowed, but can't tell if something is missing, as that could be in another file. Unlike the tools, it needs capital letters to match, eg. `Mastodon` and not `mastodon`.

## What common errors mean

Errors name the setting to look at, but never show a value that could be a secret. Nothing is posted until they're fixed, apart from those below that say otherwise.

| Error | What to do |
| ----- | ---------- |
| `Setting not recognised: NEWS.Mastodon.Visiblity. Mastodon accounts accept: ...` | Check the spelling, and that the network [has that setting](#settings). |
| `Network not recognised: NEWS.Mastdon. Use one of: ...` | Check the spelling, and that the levels are in order: an account, then a network, then settings. |
| `NEWS.Mastodon.Visibility isn't valid. Use one of: ...` | Use one of the values that it lists. |
| `presence.json isn't valid JSON. Check line 3, near character 5.` | Look for a missing or extra comma just before there, or a name without double quotes. |
| `presence.json gives a setting more than once: ...` | Remove one of them. To override a setting, put it in another file. |
| `--json-parameter needs a path and a value, eg. ...` | Put it in single quotes, with all three names: `'$.NEWS.Mastodon.MaxLength: 500'` |
| `There are no accounts. List their names in PRESENCE_ACCOUNTS...` | The posting tool was given no configuration. Add `--json-path`, for example. |
| `No credentials found for account: CLUB...` | `PRESENCE_ACCOUNTS` lists an account that isn't configured. Check its spelling. |
| `Missing credential: NEWS_Mastodon_AccessToken` | The account needs this, and no source had it. Did you forget `--json-path secrets.json`? |
| `No thread was formatted for Mastodon. Add it to --networks when formatting, or remove this account.` | Add the network to `-n`. Or list only the accounts to use in `PRESENCE_ACCOUNTS`. Other accounts are still posted to. |
| `Warning: CLUB is in the JSON configuration, but PRESENCE_ACCOUNTS doesn't list it...` | If you meant to post to it, add it to `PRESENCE_ACCOUNTS`. Other accounts are still posted to. |
| `The thread for Mastodon (NEWS) couldn't be composed: Insufficient space for text in post 1...` | The tags nearly fill a post, or `MaxLength` is very low. Use fewer or shorter tags, or a higher [`MaxLength`](#maxlength) if the network allows it. |
| `Warning: NEWS Mastodon: MaxLength only affects formatting, and the thread was formatted without it...` | Next time, give the setting to the formatting tool, or give both tools the same file. This thread was posted without it. |
| `Warning: NEWS Mastodon: MaxLength is 500 here, but the thread was formatted with 300...` | If you meant to use 300 for this thread, there's nothing to do. Otherwise, next time, give both tools the same value. |
| `The formatted thread has a setting that it can't: ...` | The thread was changed after it was formatted. Format it again. |
