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

| Script                      | Purpose                                                                                    | Output directory |
| --------------------------- | ------------------------------------------------------------------------------------------ | ---------------- |
| `prepare-cli-binaries.sh`   | Build the CLI tools: `Presence.SocialFormat.Console` and `Presence.Posting.Console`        | `release`        |
| `prepare-nuget-packages.sh` | Build the Nuget packages: `Presence.SocialFormat.Lib` and `Presence.Posting.Lib`           | `nuget`          |

`release` then holds:

- `Presence-<system>.zip` for each system: two standalone tools, which don't need .NET
- `Presence.zip`: compact tools for every system, which need the .NET 10 runtime. Older copies of the GitHub Actions and download script use this, so don't change its name or folders.

Use `scripts/test-binaries.sh release/standalone/<system>` to test the tools for your own system.

When a release is published, `on-release-add-binaries` builds the same files, tests them on each system, and adds them to the release.

### Homebrew

Once a release has its binaries, update the formula in [homebrew-presence](https://github.com/instantiator/homebrew-presence).

## Publication to Nuget

Library packages are published to Nuget.

Create a [release](https://github.com/instantiator/presence/releases) from the main branch, specifying the latest tag you have applied, to trigger build and publication of packages to Nuget.
