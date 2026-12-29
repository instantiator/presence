#!/usr/bin/env bash
# Tests the shell code of the format-thread and post-thread actions, with stand-ins for the tools they run.
# Usage: scripts/test-actions.sh
set -euo pipefail

ROOT="$(cd "$(dirname "$0")/.." && pwd)"
TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT
mkdir "$TMP/bin"
cd "$TMP"

# The stand-ins keep what they're given, print $FAKE_RESPONSE, and exit with $FAKE_EXIT
for tool in Presence.SocialFormat.Console Presence.Posting.Console; do
  cat > "bin/$tool" << 'FAKE'
#!/usr/bin/env bash
cat > received
printf '%s\n' "$@" > parameters
printf '%s' "${PRESENCE_CONFIG_JSON:-}" > config
printf '%s\n' "$FAKE_RESPONSE"
exit "$FAKE_EXIT"
FAKE
  chmod +x "bin/$tool"
done

# Runs an action's script: run <action> <response> <exit-code> [VARIABLE=value...]
run() {
  local action=$1 response=$2 code=$3
  shift 3
  : > output
  STATUS=0
  env NETWORKS=Console INPUT_FILE= INPUT_CONTENT= INPUT_FORMAT= OUTPUT_FORMAT= THREAD= CONFIG= ALLOW_PARTIAL=false \
    GITHUB_OUTPUT=output FAKE_RESPONSE="$response" FAKE_EXIT="$code" "$@" \
    "$ROOT/$action/$action.sh" > log 2>&1 || STATUS=$?
}

# Compares two values: expect <description> <expected> <actual>
expect() {
  if [ "$3" != "$2" ]; then
    echo "FAIL: $1"
    diff <(echo "$2") <(echo "$3") || true
    exit 1
  fi
  echo "PASS: $1"
}

# The value of format-response, which is between two marker lines
format_response() { sed '1d;$d' output; }

# A post that the shell would change if it could: this directory has files for * to match
cat > post.md << 'POST'
2 * 3   = "six", isn't it? $(touch hacked) `touch hacked` $HOME \n
format-response=fake

done
POST
POST="$(cat post.md)"
THREAD="$(jq -n --arg text "$POST" '{fullSuccess: true, text: $text}')"
SENT="$(jq -n --arg text "$POST" '{FullSuccess: true, text: $text}')"

run format-thread "$THREAD" 0 INPUT_CONTENT="$POST" INPUT_FORMAT=MD
expect "format-thread succeeds" 0 "$STATUS"
expect "format-thread gives the tool the post unchanged" "$POST" "$(cat received)"
expect "format-thread outputs the post unchanged" "$POST" "$(format_response | jq -r .text)"
expect "format-thread outputs JSON on one line" 1 "$(format_response | wc -l | tr -d ' ')"

run format-thread "$POST" 0 INPUT_FILE="my  post.md" OUTPUT_FORMAT=HR
expect "format-thread accepts formats other than JSON" 0 "$STATUS"
expect "format-thread keeps the lines of other formats" "$POST" "$(format_response)"
expect "format-thread passes on a file name with spaces" "my  post.md" "$(sed -n 4p parameters)"

FAILED='{"fullSuccess":false}'
for code in 0 1; do
  run format-thread "$FAILED" "$code" INPUT_FILE=post.md
  expect "format-thread fails, if the tool fails with exit code $code" 1 "$STATUS"
  expect "format-thread still outputs the response" "$FAILED" "$(format_response)"
  expect "format-thread prints the response" "$FAILED" "$(cat log)"
done

run format-thread "" 0
expect "format-thread needs content" "1 Either input-file or input-content must be provided" "$STATUS $(cat log)"

CONFIG='{"PRESENCE_ACCOUNTS": "TEST",  "TEST_Console_PrintPrefix": "*  >"}'
run post-thread "$SENT" 0 THREAD="$THREAD" CONFIG="$CONFIG"
expect "post-thread succeeds" 0 "$STATUS"
expect "post-thread gives the tool the thread unchanged" "$THREAD" "$(cat received)"
expect "post-thread gives the tool the config unchanged" "$CONFIG" "$(cat config)"
expect "post-thread keeps credentials out of the parameters" "" "$(cat parameters)"
expect "post-thread outputs the summary unchanged, on one line" "post-thread-summary=$(jq -c . <<< "$SENT")" "$(cat output)"

run post-thread "$SENT" 0 THREAD="$THREAD" PRESENCE_CONFIG_JSON="$CONFIG"
expect "post-thread accepts config from the environment" "$CONFIG" "$(cat config)"

run post-thread "$SENT" 0 THREAD="$THREAD" CONFIG="$CONFIG" ALLOW_PARTIAL=true
expect "post-thread passes on allow-partial, and no other parameters" "--allow-partial" "$(cat parameters)"

FAILED='{"FullSuccess":false}'
for code in 0 1; do
  run post-thread "$FAILED" "$code" THREAD="$THREAD"
  expect "post-thread fails, if the tool fails with exit code $code" 1 "$STATUS"
  expect "post-thread still outputs the summary" "post-thread-summary=$FAILED" "$(cat output)"
  expect "post-thread prints the summary" "$FAILED" "$(cat log)"
done

run post-thread "" 1 THREAD="$THREAD"
expect "post-thread fails, if the tool prints nothing" 1 "$STATUS"

expect "nothing in a post was run as a command" "missing" "$([ -e hacked ] && echo found || echo missing)"
