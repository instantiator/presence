#!/usr/bin/env bash
# Tests that the command line tools run on this system, by posting a thread to the Console network only.
# Usage: scripts/test-binaries.sh <directory>
set -euo pipefail

TOOLS=${1:?Provide the directory that holds the tools}

THREAD=$("$TOOLS/Presence.SocialFormat.Console" --networks Console --input-format MD <<< "Hello from the Presence tools")
SUMMARY=$(PRESENCE_ACCOUNTS=TEST0 TEST0_CONSOLE_PRINTPREFIX="[TEST0]" "$TOOLS/Presence.Posting.Console" <<< "$THREAD")

if ! jq -e '.FullSuccess == true' <<< "$SUMMARY" >/dev/null; then
  echo "FAIL: the tools in $TOOLS didn't post a thread: $SUMMARY" >&2
  exit 1
fi
echo "PASS: the tools in $TOOLS format and post a thread"
