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

## Publication to Nuget

Library packages are published to Nuget.

Create a [release](https://github.com/instantiator/presence/releases) from the main branch, specifying the latest tag you have applied, to trigger build and publication of packages to Nuget.
