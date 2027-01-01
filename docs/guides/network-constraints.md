# Network constraints

Handling for the constraints described below are built into the library and tools. Under most circumstances, you won't need to worry about the character and image limits, or API rate limits. Content will be automatically split into threads, and [words, links and images](create-with-markdown.md) that don't fit a post are handled. Posting will be rate limited to meet each network's requirements.

Network constraints may change at any time. The values below reflect knowledge encoded into Presence libraries and tools.

This information was last checked: `2025-02-17`

## Thread composition

For more information on each network's default configuration, see each `IThreadComposer` in the source code...

| `SocialNetwork` | `IThreadComposer`       | Character limit | Images (1st post) | Images (subsequently) | Notes       |
| --------------- | ----------------------- | --------------- | ----------------- | --------------------- | ----------- |
| `Console`       | `ConsoleThreadComposer` | `100`           | 4                 | 4                     | For testing |
| `AT`            | `ATThreadComposer`      | `300`           | 4                 | 4                     | eg. Bluesky. Images can be [up to 2 MB](networks/setup-at.md#images-on-at) |
| `SlackWebhook`  | `SlackThreadComposer`   | [`4000`](#how-slack-counts-characters) | 4                 | 4                     | [Only posts images that are on the web](networks/setup-slack.md) |
| `Slack`         | `SlackAppThreadComposer` | [`4000`](#how-slack-counts-characters) | 4                 | 4                     | Posts [PNG, JPEG and GIF images](networks/setup-slack.md#images-on-slack), and replies in threads |
| `Mastodon`      | `MastodonThreadComposer` | [`500`](#how-mastodon-counts-characters) | 4                 | 4                     | Any Mastodon server. Images can usually be [up to 16 MB](networks/setup-mastodon.md#images-on-mastodon) |
| `DiscordWebhook` | `DiscordThreadComposer` | [`2000`](#how-discord-counts-characters) | 10                | 10                    | [Threads aren't replies yet](https://github.com/instantiator/presence/issues/73), except in a [forum](networks/setup-discord.md#post-to-a-forum) |

### How Slack counts characters

Slack recommends messages of up to 4,000 characters, so Presence starts a new post after that. Slack would otherwise divide the text itself, sometimes in the middle of a link. When we tested it in December 2026, it also lost everything after 16,000 characters, without an error.

Presence counts everything it sends: a link's address as well as its text, and `&`, `<` and `>` as the 4 or 5 characters they're sent as. So a post can end a little before the 4,000 characters you see.

A link's address can't be shortened. If it's too long for a post by itself (nearly 4,000 characters), composing the thread fails.

### How Mastodon counts characters

Mastodon counts a web address as 23 characters, however long it is. The exception is an address that it doesn't make a link of, eg. `http://localhost:5000` or `https://printer.local`, which counts in full. It counts an emoji as 1, but Presence counts most as 2 or more, so a post can end a little early.

Some servers allow longer posts than 500 characters. To use the extra room, set [`MaxLength`](configuration.md#maxlength).

Mastodon counts an animated GIF as a video, and refuses a post that has one along with any other image. See: [Images on `Mastodon`](networks/setup-mastodon.md#images-on-mastodon)

### How Discord counts characters

Discord counts a link's address as well as its text. So a post with links can end a little before the 2,000 characters you see.

A link's address can't be shortened. If it's too long for a post by itself (nearly 2,000 characters), composing the thread fails.

## Thread posting

Each network's rate-limiting mechanism works differently. The quick summaries in the table below lose a lot of detail. See each network's documentation for full details.

| `SocialNetwork` | `IThreadComposer`       | API rate limit (quick summary)     | Documentation                                                                       |
| --------------- | ----------------------- | ---------------------------------- | ----------------------------------------------------------------------------------- |
| `Console`       | `ConsoleThreadComposer` | ∞                                  | N/A                                                                                 |
| `AT`            | `ATThreadComposer`      | 1666 creates/hr, 11666 creates/day | [Rate limits](https://docs.bsky.app/docs/advanced-guides/rate-limits) (BlueSky API) |
| `SlackWebhook`  | `SlackThreadComposer`   | 1 post/sec (short busts < 1/sec)   | [Rate limits](https://api.slack.com/apis/rate-limits) (Slack API)                   |
| `Slack`         | `SlackAppThreadComposer` | 1 post/sec in each channel         | [Rate limits](https://docs.slack.dev/apis/web-api/rate-limits) (Slack API)          |
| `Mastodon`      | `MastodonThreadComposer` | 300 requests in 5 mins, 300 posts in 3 hrs, 30 images in 30 mins | [Rate limits](https://docs.joinmastodon.org/api/rate-limits/) (Mastodon API) |
| `DiscordWebhook` | `DiscordThreadComposer` | Set by Discord as you go. Presence sends 1 post/sec at most, and waits if it's asked to. | [Rate limits](https://docs.discord.com/developers/topics/rate-limits) (Discord API) |
