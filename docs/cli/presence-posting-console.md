# The posting tool: `Presence.Posting.Console`

This posts a thread to your accounts. The thread comes from [the formatting tool](presence-social-format-console.md).

New to the tools? Start with [the command line tools](command-line-tools.md).

## Options

None of these is required by itself, but the tool needs [a thread](#input), and at least one account. You can give accounts with any of the four options for configuration, or [with variables](../guides/configuration.md#variables-and-env-files).

| Option | What it does | If it's not given | Example |
| ------ | ------------ | ----------------- | ------- |
| `-f`, `--input-file` | The formatted thread | Reads `stdin` | `-f formatted.json` |
| `-p`, `--allow-partial` | Posts to the accounts that can connect, [even if others can't](#if-an-account-cant-connect): `true` or `false`. By itself, it means `true`. | Nothing is posted unless every account can connect | `-p` |
| `--json-path` | Accounts and settings, from a [JSON file](../guides/configuration.md). Can be repeated. | | `--json-path accounts.json` |
| `-j`, `--json-config` | Accounts and settings, [as JSON](../guides/configuration.md#ways-to-give-configuration). Can be repeated. | | `-j '{ "TEST": { "Console": { "PrintPrefix": "test>" } } }'` |
| `--json-parameter` | [One setting](../guides/configuration.md#ways-to-give-configuration). Can be repeated. | | `--json-parameter '$.TEST.Console.PrintPrefix: test>'` |
| `-e`, `--env-file` | Accounts and settings, from a [file of variables](../guides/configuration.md#variables-and-env-files) | | `-e .env` |
| `--help` | Prints the options | | `--help` |
| `--version` | Prints the tool's version | | `--version` |

To check accounts and a thread without posting, put [`validate`](command-line-tools.md#check-first-with-validate) before the options.

[Configuration](../guides/configuration.md) describes each account's credentials and settings, and [which wins](../guides/configuration.md#which-value-wins) if you give one twice.

## Input

The thread is the JSON that the formatting tool prints, unless you give that tool another `--output-format`. It has to be formatted for the network of each account that you post to.

## Examples

These use two files. `thread.md` is the thread:

```markdown
Hello from Presence! This is my first thread.

A gap between paragraphs starts a new post. #Presence
```

`accounts.json` has the accounts. This one prints posts, instead of sending them:

```json
{ "TEST": { "Console": { "PrintPrefix": "test>" } } }
```

To post to a real network, add [its credentials](../guides/configuration.md#credentials) to `accounts.json`, and change `-n`. Then keep that file secret.

### Format and post a thread

```bash
Presence.SocialFormat.Console -f thread.md -n Console | Presence.Posting.Console --json-path accounts.json
```

### Check a thread before you post it

Save the formatted thread in a file, and look at it. Then post that file:

```bash
Presence.SocialFormat.Console -f thread.md -n Console > formatted.json
Presence.Posting.Console -f formatted.json --json-path accounts.json
```

For something easier to read than JSON, format it with [`-o HR`](presence-social-format-console.md#see-how-a-thread-will-look) as well.

## Output

The tool prints a summary as JSON, grouped by account and then by network:

```json
{
  "FullSuccess": true,
  "Summaries": {
    "TEST": {
      "Console": {
        "AccountPrefix": "TEST",
        "Network": "Console",
        "Success": true,
        "PostReferences": [
          { "guid": "a679ac8a-b2ea-47ba-a20e-a6f4e4ac7470" },
          { "guid": "df46398d-13d8-4fbf-a9d8-d20b53d9fe92" }
        ],
        "Posts": 2,
        "Notifications": [],
        "ExceptionType": null,
        "ExceptionMessage": null
      }
    }
  }
}
```

- `FullSuccess` is `true` if every account was posted to. The exit code is then `0`, and otherwise `1`.
- `Success` says the same for one account on one network. If it's `false`, `ExceptionMessage` says why.
- `PostReferences` identifies each post. Most networks include a `link` to it.
- `Notifications` has any [warnings](#warnings).

`Console` prints its posts to `stderr`, so they aren't part of the summary.

## When nothing is posted

Nothing is posted, and there's no summary, if:

- the thread couldn't be formatted for one of its networks, or
- an account isn't set up correctly, eg. it has no credentials

The errors say what to fix, for every account. See also: [what common errors mean](../guides/configuration.md#what-common-errors-mean)

If the thread wasn't formatted for an account's network, only that account fails. The others are still posted to.

## Warnings

If a post is sent, but not quite as you wrote it, there's a warning. For example, a Slack webhook can't upload an image from your computer, and Mastodon cuts a hashtag short at a `-`. There's also one for each image that [`IfImageRefused`](../guides/configuration.md#ifimagerefused) leaves out, and for each setting that [only affects formatting](../guides/configuration.md#settings-go-with-the-thread), if the thread was formatted without it, or with a different value. The warning is printed to `stderr`, and is in the summary's `Notifications`:

```json
"Notifications": [
  {
    "Message": "Image not posted: file:logo.png. A Slack webhook can only show images that are on the web (https://...). To post this one, use the Slack network.",
    "NotificationType": "ImageUpload",
    "Severity": "Warning"
  }
]
```

A warning doesn't change the exit code.

## If an account can't connect

By default, nothing is posted unless every account can connect. The summary lists only the accounts that couldn't. Fix the problem, and it's safe to run the same command again.

Use `-p` / `--allow-partial` to post to the accounts that can connect, even if others can't:

```bash
Presence.SocialFormat.Console -f thread.md -n Console,Mastodon | Presence.Posting.Console --json-path accounts.json --allow-partial
```

Every account still has to be [set up correctly](#when-nothing-is-posted).

The exit code is still `1` if any account failed.

> [!WARNING]
> Once anything has been posted, running the command again posts it a second time. Check the summary first. Then, for each account that failed, format the thread for only the network that failed, and list only that account in [`PRESENCE_ACCOUNTS`](../guides/configuration.md#variables-and-env-files).

## If a thread stops part way

If something goes wrong after some of a thread's posts were sent, the summary lists those in `PostReferences`, and `Posts` says how many there are. `ExceptionMessage` gives the reason, eg. `Posting stopped after 2 of 4 posts: ...`

Running the command again would repeat the posts that were sent, so delete those first. If other accounts were posted to, [leave them out](#if-an-account-cant-connect) when you try again.

## Stopping it yourself

Press Ctrl+C to stop posting. The tool finishes sending the current post, then prints the summary, so you can see what was sent. Press it a second time to end the program straight away, without a summary.
