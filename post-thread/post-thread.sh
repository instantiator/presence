#!/usr/bin/env bash
# Posts a thread for the post-thread action, which gives its inputs as variables:
# THREAD, CONFIG, CONFIG_PATH and ALLOW_PARTIAL.
set -euo pipefail

# The tool reads this variable, along with any separate ones. NB. Never pass
# credentials as a parameter, as other processes can see those.
if [ -n "$CONFIG" ]; then export PRESENCE_CONFIG_JSON="$CONFIG"; fi

# Versions before 0.4.0 refuse this option, so only pass it when asked
OPTIONS=()
case "$(tr '[:upper:]' '[:lower:]' <<<"$ALLOW_PARTIAL")" in
true) OPTIONS+=(--allow-partial) ;;
false | "") ;;
*)
  echo "allow-partial isn't valid. Use one of: true, false" >&2
  exit 1
  ;;
esac
# One file on each line. Versions before 0.4.0 refuse this option, so only pass it when asked
while read -r FILE; do
  if [ -n "$FILE" ]; then OPTIONS+=("--json-path=$FILE"); fi
done <<<"$CONFIG_PATH"

# Older versions of bash refuse an empty list of options. If the tool fails, still pass on its summary, as some posts may have been sent
SUCCESS=true
SUMMARY="$(./bin/Presence.Posting.Console ${OPTIONS[@]+"${OPTIONS[@]}"} <<<"$THREAD")" || SUCCESS=false

# Releases up to 0.3.4 report failure only in the summary
if [ "$(jq -r .FullSuccess <<<"$SUMMARY")" != true ]; then SUCCESS=false; fi

# JSON always fits on one line
echo "post-thread-summary=$(jq -c . <<<"$SUMMARY")" >>"$GITHUB_OUTPUT"

if [ "$SUCCESS" != true ]; then
  echo "$SUMMARY"
  exit 1
fi
