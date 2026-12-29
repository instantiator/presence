#!/usr/bin/env bash
# Downloads the latest release of the Presence command line tools.
# Run with --help for usage.
set -euo pipefail

usage() {
  cat << USAGE

Downloads the latest Presence binaries for your system.

Options:
    -s <system>      --system <system>                   Which system's binaries to retrieve, from: linux-x64, linux-arm64, osx-x64, osx-arm64, win-x64
    -t <path>        --target-directory <path>           The directory to download the binaries to (optional)
    -h               --help                              Prints this help message and exits

Defaults:
    -s your own system
    -t /usr/local/bin

USAGE
}

TARGET_DIRECTORY=/usr/local/bin
SYSTEM=
RELEASES_URL=https://api.github.com/repos/instantiator/presence/releases

while [ $# -gt 0 ]; do
  case $1 in
  -t | --target-directory)
    shift
    TARGET_DIRECTORY=${1:?--target-directory needs a path}
    ;;
  -s | --system)
    shift
    SYSTEM=${1:?--system needs a value}
    ;;
  -h | --help)
    usage
    exit 0
    ;;
  *)
    echo "Unknown option $1..." >&2
    usage >&2
    exit 1
    ;;
  esac
  shift
done

# Prints the system this is running on
detect_system() {
  case "$(uname -s) $(uname -m)" in
  "Linux x86_64") echo linux-x64 ;;
  "Linux aarch64" | "Linux arm64") echo linux-arm64 ;;
  "Darwin x86_64") echo osx-x64 ;;
  "Darwin arm64") echo osx-arm64 ;;
  # Windows on ARM64 runs x64 tools
  MINGW* | MSYS*) echo win-x64 ;;
  *) uname -sm ;;
  esac
}

SYSTEM=${SYSTEM:-$(detect_system)}

# Windows binaries have an extension
case $SYSTEM in
linux-x64 | linux-arm64 | osx-x64 | osx-arm64) EXTENSION="" ;;
win-x64) EXTENSION=".exe" ;;
*)
  echo "There are no binaries for this system: $SYSTEM" >&2
  usage >&2
  exit 1
  ;;
esac

for TOOL in curl jq unzip; do
  if ! command -v "$TOOL" >/dev/null; then
    echo "$TOOL is required: brew install $TOOL / apt install $TOOL / winget install $TOOL" >&2
    exit 1
  fi
done

TMP_DIR=$(mktemp -d)
trap 'rm -rf "$TMP_DIR"' EXIT

# Find the highest version that has binaries, ignoring release candidates such as 0.4.0-rc.1
DOWNLOAD_URL=$(curl -fsSL "$RELEASES_URL" | jq -r --arg name "Presence-$SYSTEM.zip" '
  map(select(.tag_name | test("^[0-9]+(\\.[0-9]+)*$")))
  | sort_by(.tag_name | split(".") | map(tonumber))
  | map(.assets[] | select(.name == $name) | .browser_download_url)
  | last // empty')
FOLDER=""
# Until 0.4.0 is released, x64 binaries are only in 0.3.4, which has one zip for every system. Remove this once it is.
if [ -z "$DOWNLOAD_URL" ] && [[ $SYSTEM == *-x64 ]]; then
  DOWNLOAD_URL=https://github.com/instantiator/presence/releases/download/0.3.4/Presence.zip
  FOLDER="release/$SYSTEM/self-contained/"
fi
if [ -z "$DOWNLOAD_URL" ]; then
  echo "No release has binaries for $SYSTEM yet." >&2
  exit 1
fi

echo "Downloading latest release from: $DOWNLOAD_URL"
curl -fsSL -o "$TMP_DIR/Presence.zip" "$DOWNLOAD_URL"

echo "Extracting the binaries to: $TARGET_DIRECTORY"
mkdir -p "$TARGET_DIRECTORY"
for BINARY in Presence.SocialFormat.Console Presence.Posting.Console; do
  unzip -qjo "$TMP_DIR/Presence.zip" "$FOLDER$BINARY$EXTENSION" -d "$TARGET_DIRECTORY"
  chmod +x "$TARGET_DIRECTORY/$BINARY$EXTENSION"
done
