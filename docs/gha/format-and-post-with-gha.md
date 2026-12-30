# Format and post a thread with GitHub Actions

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

You should provide credentials for all networks you intend to post to.

It is recommended to store your social network credentials in GitHub Actions Secrets, to prevent their being discovered / abused.

For information about configuration keys, see: [Network specific configuration](../guides/network-specifics.md)

NB. If you have not provided a thread for each social network configured, the posts that can be sent will be sent, but the step will report failure. To use `post-thread-summary` in a later step even then, give that step `if: always()`.

By default, nothing is posted unless every account can connect, so it's safe to run the workflow again. To post to the accounts that can connect, even if others can't, set `allow-partial`:

```yaml
with:
    thread: ${{ steps.format-thread.outputs.format-response }}
    allow-partial: true
```

The step still fails if any account does. Running it again would post a second time to the accounts that worked.

This needs version 0.4.0 or later of the tools. Earlier versions always post to the accounts that can connect, and refuse this option.

There are 2 ways to provide configuration:

1. As JSON
2. As environment variables _(probably easiest to read)_

NB. Name each secret you need, rather than passing them all with `toJson(secrets)`. That would give the action secrets it has no use for, and GitHub may hold the workflow for approval as potentially malicious.

#### 1. Provide the configuration as JSON

Provide a single `config` input containing a JSON dictionary of all configuration. `toJson` adds the quotes around each secret, and escapes any special characters in it.

This is the approach shown in: [`on-push-test-actions.yaml`](https://github.com/instantiator/presence/blob/main/.github/workflows/on-push-test-actions.yaml)

```yaml
with:
    thread: ${{ steps.format-thread.outputs.format-response }}
    config: |
      {
        "PRESENCE_ACCOUNTS": "TEST0,TEST1",
        "TEST0_CONSOLE_PRINTPREFIX": "[TEST0-GHA]",
        "TEST1_AT_ACCOUNTNAME": ${{ toJson(secrets.TEST1_AT_ACCOUNTNAME) }},
        "TEST1_AT_APPPASSWORD": ${{ toJson(secrets.TEST1_AT_APPPASSWORD) }}
      }
```

#### 2. Provide environment variables _(probably easiest to read)_

Pass individual secrets as environment variables.

This also gives you item-by-item control of which information is passed to the action.

```yaml
with:
    thread: ${{ steps.format-thread.outputs.format-response }}
env:
    PRESENCE_ACCOUNTS: "TEST0,TEST1"
    TEST0_CONSOLE_PRINTPREFIX: "[TEST0-GHA]"
    TEST1_AT_ACCOUNTNAME: ${{ secrets.TEST1_AT_ACCOUNTNAME }}
    TEST1_AT_APPPASSWORD: ${{ secrets.TEST1_AT_APPPASSWORD }}
```
