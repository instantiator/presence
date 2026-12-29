#!/usr/bin/env bash
# Downloads the latest release of the Presence command line tools.
# Run with --help for usage.
set -euo pipefail

usage() {
  cat << USAGE

Downloads the latest Presence binaries for your system.

Options:
    -s <system>      --system <system>                   Which system binaries to retrieve, from: linux-x64, osx-x64, win-x64
    -t <path>        --target-directory <path>           The directory to download the binaries to (optional)
    -h               --help                              Prints this help message and exits

Defaults:
    -s linux-x64
    -t /usr/local/bin

USAGE
}

TARGET_DIRECTORY=/usr/local/bin
SYSTEM=linux-x64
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

# Windows binaries have an extension
case $SYSTEM in
linux-x64 | osx-x64) EXTENSION="" ;;
win-x64) EXTENSION=".exe" ;;
*)
  echo "Invalid system: $SYSTEM" >&2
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
DOWNLOAD_URL=$(curl -fsSL "$RELEASES_URL" | jq -r '
  map(select(.tag_name | test("^[0-9]+(\\.[0-9]+)*$")))
  | sort_by(.tag_name | split(".") | map(tonumber))
  | map(.assets[] | select(.name == "Presence.zip") | .browser_download_url)
  | last // empty')
if [ -z "$DOWNLOAD_URL" ]; then
  echo "No release with binaries was found at: $RELEASES_URL" >&2
  exit 1
fi

echo "Downloading latest release from: $DOWNLOAD_URL"
curl -fsSL -o "$TMP_DIR/Presence.zip" "$DOWNLOAD_URL"
unzip -q "$TMP_DIR/Presence.zip" -d "$TMP_DIR"

mkdir -p "$TARGET_DIRECTORY"
for BINARY in Presence.SocialFormat.Console Presence.Posting.Console; do
  echo "Copying $BINARY$EXTENSION to: $TARGET_DIRECTORY"
  cp -f "$TMP_DIR/release/$SYSTEM/$BINARY$EXTENSION" "$TARGET_DIRECTORY/"
  chmod +x "$TARGET_DIRECTORY/$BINARY$EXTENSION"
done
