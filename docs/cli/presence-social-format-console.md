# Using `Presence.SocialFormat.Console`

## Installation

You can either [install the CLI tools](install-cli-tools.md) for your system from the latest release, or build and run the latest version of the code from the source code repository.

To build and run from the repository, clone the repository (if you haven't already), and use the `format.sh` script. (You'll need to have .NET 10 installed.)

Examples in this document use installed binaries, ie. `Presence.SocialFormat.Console`. You can substitute `./format.sh` to invoke the post script if needed.

## Usage

The prebuilt binary is either `Presence.SocialFormat.Console` (Mac OS or Linux), or `Presence.SocialFormat.Console.exe` (Windows).

- Provide the `--help` parameter for more information

### Inputs

- Inputs accepted as either a file (as an `-f` / `--input-file`) parameter, or through `stdin`
- Input formats may be specified with the `-i` / `--input-format` parameter
- Input formats accepted are:
  - `-i JSON` - a JSON-formatted [`ThreadCompositionRequest`](https://github.com/instantiator/presence/blob/main/Presence.SocialFormat.Lib/DTO/ThreadCompositionRequest.cs) describing the content
  - `-i MD` - a [pseudo-markdown](https://instantiator.dev/presence/guides/create-with-markdown.html) formatted file describing the content
- A title may be given with the `-t` / `--title` parameter, for networks that need one, such as a Discord forum. Without it, the title comes from [the content](../guides/create-with-markdown.md#titles)
- Networks may be specified with the `-n` / `--networks` parameter
- Provide networks as a comma-separated list of network codes, each listed only once
- Supported networks are listed in the `--help` text, or see: [Network support](../index.md#network-support)
- To change how posts look, eg. their greatest length, use `--json-path`, `--json-config`, `--json-parameter`, `--env-file` or variables. See: [Configuration](../guides/configuration.md)

Examples of supported networks are:

- `Console` - the 'Console' network (prints to console, useful for testing)
- `AT` - an AT-network (ie. BlueSky)
- `Mastodon` - a Mastodon server
- `DiscordWebhook` - a Discord channel or forum
- `Slack` - a Slack channel, through a Slack app

### Outputs

- The output format may also be specified with the `-o` / `--output-format` parameter.
- Output formats accepted are:
  - `-o JSON` - a JSON-formatted [`ThreadCompositionResponse`](https://github.com/instantiator/presence/blob/main/Presence.SocialFormat.Lib/DTO/ThreadCompositionResponse.cs)
  - `-o MD` - pseudo-markdown format
  - `-o HR` - a friendlier human-readable format (useful for inspecting output)

NB. JSON is most useful if you intend to post using `Presence.Posting.Console`. Use the same version of both tools, as the posting tool may refuse a thread from another version of the formatter.

An account with its own [`MaxLength`](../guides/configuration.md#maxlength), [`TagsOnAllPosts`](../guides/configuration.md#tagsonallposts) or [`PostNumbers`](../guides/configuration.md#postnumbers) gets its own thread. Otherwise, accounts on the same network share one. The JSON also has any settings that the posting tool needs, but never credentials.

Only the formatted thread goes to `stdout`. Errors go to `stderr`.

The exit code is `0` if a thread was formatted for every network, otherwise `1`.

See also:

- [Network specific constraints](../guides/network-constraints.md)
- [SampleData](https://github.com/instantiator/presence/tree/main/SampleData)

## Examples

These examples assume that the pre-built binary is available in the working directory.

To format the sample thread for BlueSky (AT), you can pass in the request json as a file:

```bash
Presence.SocialFormat.Console -f SampleData/simple-snippets.json -n AT
```

Or pipe it in through `stdin`:

```bash
cat SampleData/simple-snippets.json | Presence.SocialFormat.Console -i JSON -n AT
```

## Input formats

Provide input as either:

- a JSON-formatted [`ThreadCompositionRequest`](https://github.com/instantiator/presence/blob/main/Presence.SocialFormat.Lib/DTO/ThreadCompositionRequest.cs), or
- a markdown-like representation of content

See: [Create threads with markdown](../guides/create-with-markdown.md)

### Example

The `SampleData/` directory contains some examples of each.

```bash
Presence.SocialFormat.Console -f SampleData/SimpleThread.md -n Console,AT -o HR
```

- `-f SampleData/SimpleThread.md` - use the markdown-like sample input file
- `-n Console,AT` - format threads for the Console (test), and AT (BlueSky) networks
- `-o HR` - render the results in a simple, human readable format

Result:

```text
Network: Console ✅
---
 ⏩ 1. Hello from Presence! Presence is a social network
#Presence #CSharp #SocialNetwork #Posting #Tool
   ---
 ⏩ 2. thread formatting and posting tool.
#Presence #CSharp #SocialNetwork #Posting #Tool
   ---
 ⏩ 3. Find out more about Presence, the social
#Presence #CSharp #SocialNetwork #Posting #Tool
   ---
 ⏩ 4. formatting library, at:
#Presence #CSharp #SocialNetwork #Posting #Tool
   ---
 ⏩ 5. https://instantiator.dev/presence
#Presence #CSharp #SocialNetwork #Posting #Tool

Network: AT ✅
---
 ⏩ 1. Hello from Presence! Presence is a social network thread formatting and posting tool. #Presence #CSharp #SocialNetwork #Posting #Tool
   ---
 ⏩ 2. Find out more about Presence, the social formatting library, at: https://instantiator.dev/presence
```
