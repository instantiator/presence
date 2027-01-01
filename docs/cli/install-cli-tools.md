# Installing the Presence CLI tools

The two tools, `Presence.SocialFormat.Console` and `Presence.Posting.Console`, run on Linux, macOS and Windows. They don't need .NET to be installed.

On Linux, they need glibc and the ICU libraries (`libicu`). Most desktop and server systems have these, but containers often leave out ICU. The tools don't run on Alpine, which doesn't use glibc.

Choose one way to install them:

1. [Homebrew](#option-1-homebrew), for macOS and Linux
2. [The download script](#option-2-the-download-script), for any system with `bash`
3. [By hand](#option-3-by-hand)
4. [From the source code](#option-4-from-the-source-code), to try changes that aren't released yet

Then check that they work:

```bash
Presence.SocialFormat.Console --version
Presence.Posting.Console --version
```

Next, see [what each tool does](command-line-tools.md), or [post your first thread](../guides/getting-started.md).

## Option 1: Homebrew

If you haven't already, install [Homebrew](https://brew.sh/). Then:

```bash
brew install instantiator/presence/presence-cli
```

Use the full name, as shown. Homebrew only installs from taps you trust, and this tells it to trust this formula.

## Option 2: The download script

[`download-latest-binaries.sh`](https://github.com/instantiator/presence/blob/main/download-latest-binaries.sh) finds the latest tools for your system. It needs `curl`, `jq` and `unzip`.

```bash
curl -fsSLO https://raw.githubusercontent.com/instantiator/presence/main/download-latest-binaries.sh
bash download-latest-binaries.sh --target-directory ./bin
```

This puts the tools in `./bin`. To run them by name, add that directory to your path. For this terminal only:

```bash
export PATH="$PWD/bin:$PATH"
```

Without `--target-directory`, it puts them in `/usr/local/bin`, which is usually in your path already. If that gives you a "Permission denied" error, run the script with `sudo`.

For its other options, use `--help`.

## Option 3: By hand

Find the newest version in the [list of releases](https://github.com/instantiator/presence/releases), and download the file for your computer:

| Computer | File |
| -------- | ---- |
| Mac with Apple silicon | `Presence-osx-arm64.zip` |
| Mac with an Intel processor | `Presence-osx-x64.zip` |
| Linux on ARM64, eg. a Raspberry Pi with a 64-bit system | `Presence-linux-arm64.zip` |
| Linux on x64 | `Presence-linux-x64.zip` |
| Windows | `Presence-win-x64.zip` |

Unzip it, and put the two tools in your path, or in the directory you wish to use them from.

> [!NOTE]
> Releases up to 0.3.4 have a single `Presence.zip`, with x64 tools only. Use those in the `self-contained` folder for your system.

If you already have the .NET 10 runtime, `Presence.zip` has much smaller tools for every system, which use it.

### If macOS blocks the tools

macOS blocks tools downloaded with a browser if it doesn't know the developer. Homebrew and the download script avoid this. If you trust the tools, you can allow them:

```bash
xattr -d com.apple.quarantine Presence.SocialFormat.Console Presence.Posting.Console
```

Or try to run each one, then go to **System Settings > Privacy & Security**, and choose [**Open Anyway**](https://support.apple.com/guide/mac-help/open-a-mac-app-from-an-unknown-developer-mh40616/mac).

## Option 4: From the source code

You need [.NET 10](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) and Git.

```bash
git clone --recurse-submodules https://github.com/instantiator/presence.git
cd presence
./format.sh --help
./post.sh --help
```

These scripts build the tools, and then run them. Run them from this folder, with `./format.sh` in place of `Presence.SocialFormat.Console`, and `./post.sh` in place of `Presence.Posting.Console`.

## Problems

If a tool does something you don't expect, please [create an issue](https://github.com/instantiator/presence/issues/new), with anything it printed.
