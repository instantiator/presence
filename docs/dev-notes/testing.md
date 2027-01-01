# Testing

The tests are in these projects:

- `Presence.SocialFormat.Lib.Tests` - unit tests for the formatting library
- `Presence.Posting.Lib.Tests` - unit and integration tests for the posting library
- `Presence.Console.Tests` - unit tests that run both command line tools, posting only to the `Console` network

Tests are categorised across all projects using the `TestCategory` attribute - with these values:

- `Unit`
- `Integration`

## Test scripts

Use the test scripts to run tests locally.

| Script                             | Purpose                                                        |
| ---------------------------------- | -------------------------------------------------------------- |
| `scripts/run-all-tests.sh`         | Run everything below, except the integration tests.            |
| `scripts/run-unit-tests.sh`        | Run all unit tests across the solution.                        |
| `scripts/run-integration-tests.sh` | Run all integration tests across the solution.                 |
| `scripts/test-actions.sh`          | Test the shell code of the GitHub Actions and download script. |
| `scripts/test-watch-prs.sh`        | Test the script that watches pull requests.                    |
| `scripts/check-config.sh`          | Check the JSON schema, and the examples that should match it.  |

`scripts/check-config.sh` checks the examples in `config/`, and each block of `json` in the documents, except for what the posting tool prints. It needs [pipx](https://pipx.pypa.io), with Python 3.11 or later. It uses the internet the first time, and again once pipx's copy of the validator is two weeks old.

`scripts/test-binaries.sh <directory>` isn't part of those. It tests that built command line tools run on your system. See [Preparing binaries](package-versioning.md#preparing-binaries).

`dev-qual/scripts/check.sh --comprehensive` uses `scripts/run-all-tests.sh`, so it never posts to real accounts.

The unit and integration test scripts accept an `-f` / `--filter` parameter to allow you to filter the tests that will run by name.

A plain `dotnet test` runs the unit tests only. `test.runsettings` (wired in through `Directory.Build.props`) excludes `Integration` tests, because they post to real accounts. `scripts/run-integration-tests.sh` clears that setting to run them.

## Dependencies

The unit tests need no accounts, and don't use the internet. Where they need a website or a social network, they run a stand-in on your own machine.

The integration tests need the internet, and accounts on the supported social networks. See [Configuration](../guides/configuration.md#credentials) for what each network needs.

## Integration testing

The integration tests connect to third party social network services, and test the ability to connect and post.

### Tests that need the internet

If a site or network is unavailable, the tests that need it are skipped with a warning. So a failure means there's a fault in our code or configuration.

Use `[OnlineTest(site)]` in place of `[TestMethod]` for this, and put the test in the `Integration` category:

```csharp
[OnlineTest(OnlineTestAttribute.Bluesky)]
[TestCategory("Integration")]
public async Task ConnectionFactory_Creates_ATConnection()
```

A failed test becomes a warning if:

- the site answered our code with a server error (`500` or above), or
- the request took too long, or
- the site doesn't answer a separate check, made without using our code

Anything else is still a failure, eg. a wrong result, a refused sign in, too many requests (`429`), or asking for the wrong address.

### Configuration

The integration tests require configuration containing account credentials for the various social network accounts they must connect to.

Configuration can be provided through a `.env` file or through environment variables. Either method requires the same key/value pairs.

For their names, see: [Variables and `.env` files](../guides/configuration.md#variables-and-env-files)

Provide the path to a configuration file with the `-e` / `--env-file` parameter to `scripts/run-integration-tests.sh`. Without it, the script uses `.env.accounts.integration` if that file exists, and otherwise expects the variables to be in the environment.

```bash
./scripts/run-integration-tests.sh -e .env.accounts.integration
```

GitHub Actions gets the same variables from [`on-push-integration-tests.yaml`](https://github.com/instantiator/presence/blob/main/.github/workflows/on-push-integration-tests.yaml). It lists the accounts in `PRESENCE_ACCOUNTS`, and takes their credentials from GitHub Secrets.

### Accounts

A number of accounts exist for integration testing across social networks.

| Social network | Account                                                                                            |
| -------------- | -------------------------------------------------------------------------------------------------- |
| BlueSky        | [presence-lib-test.bsky.social](https://bsky.app/profile/presence-lib-test.bsky.social)            |
| Discord        | A test server, with a text channel (`TEST4`) and a forum (`TEST5`)                                 |
| Mastodon       | [@presence_integration_tests@mastodon.social](https://mastodon.social/@presence_integration_tests) |

Each run leaves a forum post in the Discord forum, as a webhook can't delete one. Delete them by hand now and then.

## Continuous integration

- `on-push-build-and-test` runs `dev-qual/scripts/check.sh --comprehensive`, as you would locally. It runs for every pull request, and every push to `main`.
- `on-push-integration-tests` runs the integration tests, if the code, tests or sample data changed. It doesn't run for pull requests from forks, as GitHub doesn't give them the secrets.
- `on-push-test-actions` uses both GitHub Actions to post to the test accounts, if the actions changed on `main`. The actions use the latest release of the tools, not the latest code.
- `on-release-add-binaries` builds the command line tools, and tests them on each system. It runs for each release, and for pull requests that change the tools, the packages they use, or how they're built. Pull requests that only change the code of the libraries don't run it. For a release, it then adds them to it, and tests the actions on ARM64.
