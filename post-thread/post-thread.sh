#!/usr/bin/env bash
# Posts a thread for the post-thread action, which gives its inputs as variables:
# THREAD, CONFIG and ALLOW_PARTIAL.
set -euo pipefail

# The tool reads its accounts from here, or from separate variables if there's no config. NB. Never pass
# credentials as a parameter, as other processes can see those.
if [ -n "$CONFIG" ]; then export PRESENCE_CONFIG_JSON="$CONFIG"; fi

# Versions before 0.4.0 refuse this option, so only pass it when asked
OPTION=""
if [ "$ALLOW_PARTIAL" = true ]; then OPTION=--allow-partial; fi

# If the tool fails, still pass on its summary, as some posts may have been sent
SUCCESS=true
SUMMARY="$(./bin/Presence.Posting.Console ${OPTION:+"$OPTION"} <<<"$THREAD")" || SUCCESS=false

# Releases up to 0.3.4 report failure only in the summary
if [ "$(jq -r .FullSuccess <<<"$SUMMARY")" != true ]; then SUCCESS=false; fi

# JSON always fits on one line
echo "post-thread-summary=$(jq -c . <<<"$SUMMARY")" >>"$GITHUB_OUTPUT"

if [ "$SUCCESS" != true ]; then
  echo "$SUMMARY"
  exit 1
fi
