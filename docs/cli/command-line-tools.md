# The command line tools

Presence has two command line tools. One prepares a thread, and the other posts it.

| Tool | What it does |
| ---- | ------------ |
| [`Presence.SocialFormat.Console`](presence-social-format-console.md), the formatting tool | Turns your text into a thread for each social network, divided into posts that fit. It doesn't post anything, or need any credentials. |
| [`Presence.Posting.Console`](presence-posting-console.md), the posting tool | Posts a formatted thread to your accounts, and tells you what it posted. |

To get them, see: [Install the command line tools](install-cli-tools.md)

## How they work together

The formatting tool prints a thread, and the posting tool reads it. So join them with a pipe, `|`.

To try this without posting anything, use the `Console` network, which prints posts instead. Save this as `try.json`:

```json
{ "TEST": { "Console": { "PrintPrefix": "test>" } } }
```

Then:

```bash
echo "Hello" | Presence.SocialFormat.Console -i MD -n Console | Presence.Posting.Console --json-path try.json
```

For a real network, give the formatting tool its name, and the posting tool your account. [Post your first thread](../guides/getting-started.md) goes through each step, and [Configuration](../guides/configuration.md) describes accounts, credentials and settings.

## Which to use

| To | Use |
| -- | --- |
| See how a thread will look | The formatting tool, with [`-o HR`](presence-social-format-console.md#see-how-a-thread-will-look) |
| Post a thread | Both, joined with a pipe |
| Check a thread, then post exactly what you checked | Both, one at a time, [with a file in between](presence-posting-console.md#check-a-thread-before-you-post-it) |
| Check your configuration, without using the network | Either, with [`validate`](#check-first-with-validate) |
| Post from GitHub | [The GitHub Actions](../gha/format-and-post-with-gha.md), which run these tools for you |
| Post from your own .NET program | [The libraries](../guides/install-packages.md) |

## Check first, with `validate`

Put `validate` before a tool's options to check what you give it, and do nothing else. It doesn't use the network.

```bash
Presence.Posting.Console validate --json-path presence.json --json-path secrets.json
```

```text
Valid: NEWS Mastodon
Valid: CLUB Mastodon
No thread was given, so only the configuration was checked.
```

| | [Formatting tool](presence-social-format-console.md) | [Posting tool](presence-posting-console.md) |
| -- | -- | -- |
| Names and values of settings | Yes | Yes |
| Nothing required is missing, once every source is combined | No, as it doesn't need credentials | Yes |
| The input, if you give it | Your text, as `MD` or `JSON` | The formatted thread, and that it has one for each account's network |

Use the same options as you would without `validate`. Nothing is required, so you can check the configuration without a thread, or leave out `-n`.

If anything is wrong, the errors say what, and the exit code is `1`. They list everything that's missing, for every account.

It can't tell if a network will accept your credentials, if links work, or if each thread will fit. The tools check those when you format and post. It also doesn't notice a credential in the wrong form, such as `<your access token>` from [an example](../guides/configuration.md#start-from-an-example), so check that you've replaced those.

## What they have in common

- **Use the same version of both.** The posting tool may refuse a thread from another version of the formatting tool.
- **For a reminder of the options, use `--help`.** To find out which version you have, use `--version`.
- **Every option has a long name,** eg. `--input-file`, and most have a short one, eg. `-f`. Capital letters don't matter in either, or in the names of networks and formats, eg. `-n mastodon -o hr`.
- **Put a value in quotes if it has spaces.** If it starts with `-`, join it to the long name with `=`, eg. `--title='-30% today'`
- **Give each option once,** apart from `--json-path`, `--json-config` and `--json-parameter`.
- **Anything that isn't part of an option is an error,** and nothing is formatted or posted. So name a file with `-f thread.md`, not only `thread.md`.
- **They read a file, or `stdin`:** whatever you pipe to them. With neither, they wait for you to type something, and then press Ctrl+D (or Ctrl+Z and Enter, on Windows). To stop instead, press Ctrl+C.
- **Results go to `stdout`, as do `--help` and `--version`, and errors and warnings to `stderr`.** So you can save a result with `>`, and still see what went wrong.
- **The exit code is `0` if everything worked, otherwise `1`.** In a pipe, you get the posting tool's. If the formatting tool failed, the posting tool does too, and posts nothing.

The examples are for `bash`. Other shells, such as PowerShell, can treat quotes and long commands differently.
