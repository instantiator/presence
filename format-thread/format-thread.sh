#!/usr/bin/env bash
# Formats a thread for the format-thread action, which gives its inputs as variables:
# NETWORKS, INPUT_FILE, INPUT_CONTENT, INPUT_FORMAT, OUTPUT_FORMAT and TITLE.
set -euo pipefail

fail() {
  echo "$1"
  exit 1
}

if [ -z "$INPUT_FILE" ] && [ -z "$INPUT_CONTENT" ]; then fail "Either input-file or input-content must be provided"; fi
if [ -n "$INPUT_FILE" ] && [ -n "$INPUT_CONTENT" ]; then fail "Only one of input-file or input-content can be provided"; fi
if [ -n "$INPUT_CONTENT" ] && [ -z "$INPUT_FORMAT" ]; then fail "input-format must be provided if input-content is provided"; fi

OPTIONS=(--networks "$NETWORKS")
if [ -n "$INPUT_FILE" ]; then OPTIONS+=(--input-file "$INPUT_FILE"); fi
if [ -n "$INPUT_FORMAT" ]; then OPTIONS+=(--input-format "$INPUT_FORMAT"); fi
if [ -n "$OUTPUT_FORMAT" ]; then OPTIONS+=(--output-format "$OUTPUT_FORMAT"); fi
# The tool refuses a title that has line breaks, or begins with a space
TITLE="$(tr -s '[:space:]' ' ' <<<"$TITLE" | sed 's/^ //; s/ $//')"
# Versions before 0.4.0 refuse this option, so only pass it when asked. With =, a title can begin with a dash.
if [ -n "$TITLE" ]; then OPTIONS+=("--title=$TITLE"); fi

# Without an input file, the tool reads the content from stdin. If it fails, still pass on what it printed.
SUCCESS=true
RESPONSE="$(./bin/Presence.SocialFormat.Console "${OPTIONS[@]}" <<<"$INPUT_CONTENT")" || SUCCESS=false

if [ "${OUTPUT_FORMAT:-JSON}" = JSON ]; then
  # Releases up to 0.3.4 report failure only in the response
  if [ "$(jq -r .fullSuccess <<<"$RESPONSE" 2>/dev/null)" != true ]; then SUCCESS=false; fi
  # Fit JSON on one line, and leave anything else (such as an error) as it is
  RESPONSE="$(jq -c . <<<"$RESPONSE" 2>/dev/null || printf '%s' "$RESPONSE")"
fi

# Other formats have several lines, so mark where the output ends with something a post can't contain by chance
END="$(openssl rand -hex 16)"
printf 'format-response<<%s\n%s\n%s\n' "$END" "$RESPONSE" "$END" >>"$GITHUB_OUTPUT"

if [ "$SUCCESS" != true ]; then fail "$RESPONSE"; fi
