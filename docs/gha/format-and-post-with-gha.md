# Format and post a thread with GitHub Actions

<!-- Without this, GitHub Pages would remove the GitHub Actions expressions from this page. {% raw %} -->

This process is split into two steps, each served by a different GitHub Action:

1. `instantiator/presence/format-thread` - formats thread content for each social network specified
2. `instantiator/presence/post-thread` - posts a formatted thread to social networks specified (using credentials specified)

Output from the first step is a fully formatted set of threads, one for each network type. This can then be passed into the second step as an input alongside social network credentials to send the posts.

The actions run on Linux and macOS runners, x64 or ARM64. They download the tools they need, so there is nothing to install.

ARM64 runners need version 0.4.0 or later of the tools.

For a worked example, see the sample workflow found in:

* [`on-push-test-actions.yaml`](https://github.com/instantiator/presence/blob/main/.github/workflows/on-push-test-actions.yaml)

## Formatting

Use the `instantiator/presence/format-thread` action:

```yaml
- uses: actions/checkout@v7
- name: Format sample thread
  id: format-thread
  uses: instantiator/presence/format-thread@main
  with:
    networks: 'Console,AT'
    input-file: 'SampleData/SimpleThread.md'
```

In this example, the formatter prepares a thread found in a file: `SimpleThread.md`

The `id` field is essential if you wish to pass the output from this step on, eg. as `${{ steps.format-thread.outputs.format-response }}`

Here the inputs, under `with:` provide key information:

* `networks:` - a comma-separated list of networks to format a content for
* `input-file:` - a source file providing the input content (here, it's in 'markdown-like' syntax)

Alternatively, provide content directly rather than from a file:

```yaml
    input-format: 'MD'
    input-content: |
      This is a simple thread.

      With two posts.
```

`input-content` and `input-file` are mutually exclusive. `input-format` is required if `input-content` is provided.

To give the thread a title, for networks that need one, such as a [Discord forum](../guides/networks/setup-discord.md#post-to-a-forum), set `title`:

```yaml
    title: 'Version 2 is out'
```

Without it, the title comes from [the content](../guides/create-with-markdown.md#titles). This input needs version 0.4.0 or later of the tools.

To change how posts look, eg. their greatest length, give the same [configuration](#configuration-options) to this action as to the next. It doesn't need credentials.

For information about preparing content, see:

* [Create threads with markdown](../guides/create-with-markdown.md)

## Posting

Use the `instantiator/presence/post-thread` action:

```yaml
- name: Post sample thread to console
  id: post-thread
  uses: instantiator/presence/post-thread@main
  with:
    thread: ${{ steps.format-thread.outputs.format-response }}
```

The `id` field is optional, but helpful if you want to refer to its output later, eg. as `${{ steps.post-thread.outputs.post-thread-summary }}`

This step will also need some configuration to tell it about network credentials...

### Configuration options

Say which accounts to post to, and give each one's credentials. For the names to use, see: [Configuration](../guides/configuration.md)

Keep anything secret in GitHub Actions Secrets, and name each one that you need, rather than passing them all with `toJson(secrets)`. That would give the action secrets it has no use for, and GitHub may hold the workflow for approval as potentially malicious.

There are 3 ways to provide configuration, and you can use them together. If a setting is given more than once, variables win over `config-path`, which wins over `config`.

#### 1. Settings in a file, and secrets in the workflow

Keep settings in a file in your repository, eg. [`presence.json`](../guides/configuration.md#keep-settings-and-secrets-apart), and give it to both actions with `config-path`. Check out the repository first.

```yaml
- uses: actions/checkout@v7
- id: format-thread
  uses: instantiator/presence/format-thread@main
  with:
    networks: 'Mastodon'
    input-file: 'thread.md'
    config-path: 'presence.json'
- uses: instantiator/presence/post-thread@main
  with:
    thread: ${{ steps.format-thread.outputs.format-response }}
    config-path: 'presence.json'
    config: |
      {
        "NEWS": {
          "Mastodon": { "AccessToken": ${{ toJson(secrets.NEWS_MASTODON_ACCESSTOKEN) }} }
        }
      }
```

`toJson` adds the quotes around each secret, and escapes any special characters in it.

For more than one file, put each on its own line. Later files win:

```yaml
    config-path: |
      presence.json
      overrides.json
```

This needs version 0.4.0 or later of the tools. Earlier versions of `post-thread` only accept `config` with [long names](../guides/configuration.md#variables-and-env-files), eg. `"NEWS_Mastodon_AccessToken"`, along with `PRESENCE_ACCOUNTS`, and then ignore any variables.

#### 2. Everything in the workflow, as JSON

Use `config` by itself. This layout also needs version 0.4.0 or later:

```yaml
with:
    thread: ${{ steps.format-thread.outputs.format-response }}
    config: |
      {
        "TEST": {
          "Console": { "PrintPrefix": "[TEST]" }
        },
        "NEWS": {
          "AT": {
            "AccountName": "someone.bsky.social",
            "AppPassword": ${{ toJson(secrets.NEWS_AT_APPPASSWORD) }}
          }
        }
      }
```

#### 3. Everything in the workflow, as variables

```yaml
with:
    thread: ${{ steps.format-thread.outputs.format-response }}
env:
    PRESENCE_ACCOUNTS: "TEST,NEWS"
    TEST_CONSOLE_PRINTPREFIX: "[TEST]"
    NEWS_AT_ACCOUNTNAME: "someone.bsky.social"
    NEWS_AT_APPPASSWORD: ${{ secrets.NEWS_AT_APPPASSWORD }}
```

### If some accounts fail

NB. If you have not provided a thread for each social network configured, the posts that can be sent will be sent, but the step will report failure. To use `post-thread-summary` in a later step even then, give that step `if: always()`.

By default, nothing is posted unless every account can connect, so it's safe to run the workflow again. To post to the accounts that can connect, even if others can't, set `allow-partial`:

```yaml
with:
    thread: ${{ steps.format-thread.outputs.format-response }}
    allow-partial: true
```

It accepts `true` or `false`, and anything else is an error.

The step still fails if any account does. Running it again would post a second time to the accounts that worked.

This needs version 0.4.0 or later of the tools. Earlier versions always post to the accounts that can connect, and refuse this option.

<!-- {% endraw %} -->
