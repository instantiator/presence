# Add a network

To support another social network, add a few small classes. Presence finds them by itself, so there's nothing to register.

`SlackWebhook` is a good example to copy. Its files are listed below.

## 1. Name the network

Add it to the [`SocialNetwork`](https://github.com/instantiator/presence/blob/main/Presence.SocialFormat.Lib/Networks/SocialNetwork.cs) enum. This is the name people use for `--networks`, and in their account settings. Editors show its summary when people write their configuration, so write it for them, in plain text.

## 2. Format threads for it

In `Presence.SocialFormat.Lib/Networks/<network>/`:

| Add a class for | Example | What it does |
| --------------- | ------- | ------------ |
| The composer | [`SlackThreadComposer`](https://github.com/instantiator/presence/blob/main/Presence.SocialFormat.Lib/Networks/Slack/SlackThreadComposer.cs) | Extends `SimpleThreadComposer` with the network's rules, eg. the longest post, and where tags go. |

If the network counts anything besides the characters a post shows, eg. the address of each link, set `CountLength` in the composer's `PostRenderRules`. For an example, see how Slack's uses [`SlackMrkdwn`](https://github.com/instantiator/presence/blob/main/Presence.SocialFormat.Lib/Networks/Slack/SlackMrkdwn.cs).

If the network can't link text, set `ShowLinkUrls`, so that each link's address follows its text. For an example, see [`MastodonThreadComposer`](https://github.com/instantiator/presence/blob/main/Presence.SocialFormat.Lib/Networks/Mastodon/MastodonThreadComposer.cs).

If each server chooses how long a post can be, add the network to `LongestPost` in [`SettingTypes`](https://github.com/instantiator/presence/blob/main/Presence.SocialFormat.Lib/Config/SettingTypes.cs). Otherwise, an account's `MaxLength` can't be higher than in the composer's rules.

Give every parameter of its constructor a default value.

## 3. Post to it

In `Presence.Posting.Lib/Connections/<network>/`:

| Add a class for | Example | What it does |
| --------------- | ------- | ------------ |
| The account | [`SlackWebhookAccount`](https://github.com/instantiator/presence/blob/main/Presence.Posting.Lib/Connections/Slack/SlackWebhookAccount.cs) | Extends `AbstractNetworkAccount`, to say which credentials it needs. |
| The connection | [`SlackWebhookConnection`](https://github.com/instantiator/presence/blob/main/Presence.Posting.Lib/Connections/Slack/SlackWebhookConnection.cs) | Extends `AbstractNetworkConnection`, to connect, post and delete. |
| A reference to a post | [`SlackWebhookPostReference`](https://github.com/instantiator/presence/blob/main/Presence.Posting.Lib/Connections/Slack/SlackWebhookPostReference.cs) | Implements `INetworkPostReference`, to identify a post, so that it can be replied to or deleted. |

Say which settings and credentials the network has in [`SettingTypes`](https://github.com/instantiator/presence/blob/main/Presence.SocialFormat.Lib/Config/SettingTypes.cs). See [Add a setting](#add-a-setting).

For the connection:

- Give it one public constructor, which takes only your account class.
- If the network limits how often you can post, set `MinInterval`, and call `RateLimitAsync` before each request.
- To upload images, read each with `ReadAsync`. If people give the address of their server, read it with `ToServerUri`. Both explain what's wrong if they fail. For an example, see [`MastodonConnection`](https://github.com/instantiator/presence/blob/main/Presence.Posting.Lib/Connections/Mastodon/MastodonConnection.cs).
- Once a post is being sent, don't cancel it, as it would be unclear whether it had arrived. Pass `CancellationToken.None` to that request.
- Never put credentials in an error message.
- If part of a post can't be sent, but the rest can, add a warning to the reference's `Notifications`.

The base class does the rest, including sending threads, and checking that the account has its credentials.

## 4. Test it

- Add the network to `FactoryTests` in both test projects.
- Write unit tests that use a stand-in for the network, as `SlackWebhookConnectionTests` does. If you use your own `HttpClient`, `FakeServer` can answer it, as in `MastodonConnectionTests`.
- Write integration tests that post to a test account, as `SlackConnectionTests` does. See [Testing](testing.md).
- Add the test account's settings to [`on-push-integration-tests.yaml`](https://github.com/instantiator/presence/blob/main/.github/workflows/on-push-integration-tests.yaml), and its prefix to `PRESENCE_ACCOUNTS` there. Take anything private from a secret, which a maintainer needs to add to the repository.

## 5. Document it

- Add an example with every setting to [`config/`](https://github.com/instantiator/presence/tree/main/config), eg. `mastodon.example.json`, and link to it from [Configuration](../guides/configuration.md#start-from-an-example). `ExampleConfigTests` fails without it.
- Add a page to `docs/guides/networks/` about setting up an account, and link to it from [Configuration](../guides/configuration.md) and [the index](../index.md).
- Add the network to the tables in [Network constraints](../guides/network-constraints.md) and [the index](../index.md).

## Add a setting

1. Add it to [`SettingTypes`](https://github.com/instantiator/presence/blob/main/Presence.SocialFormat.Lib/Config/SettingTypes.cs), the one list of settings. It has each one's networks, values, description and default.
2. If it's new, add its name to [`NetworkCredentialType`](https://github.com/instantiator/presence/blob/main/Presence.Posting.Lib/Constants/NetworkCredentialType.cs) too.
3. Use it. A connection reads it with `Setting`, which makes it lower case if it has a list of values, and otherwise leaves it as it was written. If it changes how threads are formatted, use it in `ForAccount`, in [`ThreadBuilder`](https://github.com/instantiator/presence/blob/main/Presence.SocialFormat.Lib/Thread/Builder/ThreadBuilder.cs), and set `IsForFormatting` in the list. The posting tool then warns if its value isn't the one that the thread was formatted with.
4. Describe it in [Configuration](../guides/configuration.md).
5. Add it to the example for each of its networks, in [`config/`](https://github.com/instantiator/presence/tree/main/config). Give its default. If it has none, use a placeholder in `<` and `>` for a credential, or a blank for anything else. `ExampleConfigTests` fails if it's missing, or changes how threads look.

## The JSON schema

Don't edit `docs/presence.schema.json`. It's generated from the list of settings, and from the networks' usual rules, required credentials, and summaries in `SocialNetwork`.

To update it, run:

```bash
scripts/update-schema.sh
```

If you [use dev-qual's git hooks](../CONTRIBUTING.md#git-hooks), this happens by itself when you commit a change to the settings. It uses what you've staged, so if you hold back part of a file, the schema doesn't include that part yet. `SchemaTests` fails if the schema is out of date.

To change anything else about the schema, edit [`SchemaGenerator`](https://github.com/instantiator/presence/blob/main/Presence.Posting.Lib.Tests/SchemaGenerator.cs).

If you change `SchemaGenerator`, an example, or JSON in the documents, check that the schema is valid, and that it accepts them:

```bash
scripts/check-config.sh
```
