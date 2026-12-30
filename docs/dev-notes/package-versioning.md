# Package versioning

To version a package, first attach an appropriate tag to the current commit, and push with tags, eg.

```bash
git tag 0.2.1
git push --tags
```

> [!NOTE]
> For now, all packages share a common version.

## Preparing binaries

Test the binary build process with provided scripts:

| Script                      | Purpose                                                                                                    | Output directory |
| --------------------------- | ---------------------------------------------------------------------------------------------------------- | ---------------- |
| `prepare-cli-binaries.sh`   | Build the CLI tools: `Presence.SocialFormat.Console` and `Presence.Posting.Console`                        | `release`        |
| `prepare-nuget-packages.sh` | Build the Nuget packages: `Instantiator.Presence.SocialFormat.Lib` and `Instantiator.Presence.Posting.Lib` | `nuget`          |

`release` then holds:

- `Presence-<system>.zip` for each system: two standalone tools, which don't need .NET
- `Presence.zip`: compact tools for every system, which need the .NET 10 runtime. Older copies of the GitHub Actions and download script use this, so don't change its name or folders.

Use `scripts/test-binaries.sh release/standalone/<system>` to test the tools for your own system.

When a release is published, `on-release-add-binaries` builds the same files, tests them on each system, and adds them to the release.

### Homebrew

Once a release has its binaries, update the formula in [homebrew-presence](https://github.com/instantiator/homebrew-presence).

## Publication to Nuget

Library packages are published to Nuget. Up to 0.3.4, their names didn't start with `Instantiator`.

Create a [release](https://github.com/instantiator/presence/releases) from the main branch, specifying the latest tag you have applied, to trigger build and publication of packages to Nuget.

### How Nuget trusts the release

There's no stored key. `on-release-publish-nuget` asks Nuget for a temporary one, through [trusted publishing](https://learn.microsoft.com/en-us/nuget/nuget-org/trusted-publishing). That needs:

- a policy on nuget.org, under **Trusted Publishing** in the menu of the account that owns the packages:

  | Field            | Value                                                                       |
  | ---------------- | --------------------------------------------------------------------------- |
  | Repository Owner | `instantiator`                                                              |
  | Repository       | `presence`                                                                  |
  | Workflow File    | `on-release-publish-nuget.yaml`. If you rename the workflow, change it here |
  | Environment      | empty                                                                       |

  Its scopes must allow new packages as well as new versions, and cover both packages' names.

- a repository secret, `NUGET_USER`: the username of whoever created the policy, not their email address
