#!/usr/bin/env bash
# Tests watch-prs.sh against a fake `gh`, which replays a PR from open to merged.
# Usage: scripts/test-watch-prs.sh
set -euo pipefail

SCRIPT="$(cd "$(dirname "$0")" && pwd)/watch-prs.sh"
TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT
mkdir "$TMP/bin"
git init -q "$TMP/repo"
cd "$TMP/repo"

# Each call to the fake returns the next numbered response, and fails when there isn't one
cat > "$TMP/bin/gh" << 'FAKE'
#!/usr/bin/env bash
n=$(($(cat "$FAKE_DIR/calls" 2>/dev/null || echo 0) + 1))
echo "$n" > "$FAKE_DIR/calls"
cat "$FAKE_DIR/$n.json"
FAKE
chmod +x "$TMP/bin/gh"

# Writes a numbered response: respond <n> <open-prs> <finished-prs>
respond() {
  echo "{\"data\":{\"viewer\":{\"login\":\"me\"},\"repository\":{\"open\":{\"nodes\":[$2]},\"finished\":{\"nodes\":[$3]}}}}" > "$TMP/$1.json"
}

OLD='{"number":1,"title":"Old","url":"u1","state":"MERGED","closedAt":"t0","baseRefName":"main"}'
MERGED='{"number":2,"title":"New","url":"u2","state":"MERGED","closedAt":"t1","baseRefName":"main"}'
OPEN='{"number":2,"title":"New","url":"u2","author":{"login":"me"},
  "comments":{"nodes":[
    {"id":"c1","url":"uc1","body":"Why\n\tthis?","author":{"login":"them"}},
    {"id":"c2","url":"uc2","body":"🤖 Claude Code: because","author":{"login":"me"}},
    {"id":"c3","url":"uc3","body":"🤖 Claude Code: spoofed","author":{"login":"them"}},
    {"id":"c4","url":"uc4","body":"My own comment","author":{"login":"me"}},
    {"id":"c5","url":"uc5","body":"Deleted account","author":null}]},
  "reviews":{"nodes":[
    {"id":"r1","url":"ur1","body":"","state":"CHANGES_REQUESTED","author":{"login":"them"},"comments":{"nodes":[
      {"id":"rc1","url":"urc1","body":"Rename this","author":{"login":"them"}}]}},
    {"id":"r2","url":"ur2","body":"draft","state":"PENDING","author":{"login":"me"},"comments":{"nodes":[
      {"id":"rc2","url":"urc2","body":"draft","author":{"login":"me"}}]}},
    {"id":"r3","url":"ur3","body":"","state":"COMMENTED","author":{"login":"them"},"comments":{"nodes":[]}}]}}'

# Compares the watcher's output to what's expected: expect <description> <expected>
expect() {
  local actual
  actual="$(PATH="$TMP/bin:$PATH" FAKE_DIR="$TMP" POLL_SECONDS=0 bash "$SCRIPT" 2>/dev/null)"
  if [ "$actual" != "$2" ]; then
    echo "FAIL: $1"
    diff <(echo "$2") <(echo "$actual") || true
    exit 1
  fi
  echo "PASS: $1"
}

# Checks 2 and 3 repeat the first response, 4 to 8 fail, and 9 sees the merge
respond 1 "$OPEN" "$OLD"
cp "$TMP/1.json" "$TMP/2.json"
cp "$TMP/1.json" "$TMP/3.json"
respond 9 "" "$MERGED,$OLD"
expect "reports each event once, skipping agent replies, drafts, and PRs never seen open" \
"PR #2: open, by me: New u2
PR #2: comment from them: Why this? uc1
PR #2: comment from them: 🤖 Claude Code: spoofed uc3
PR #2: comment from me: My own comment uc4
PR #2: comment from ghost: Deleted account uc5
PR #2: review from them, CHANGES_REQUESTED:  ur1
PR #2: comment from them: Rename this urc1
Can't read PRs from GitHub: 5 checks in a row have failed. Still trying.
PR #2: MERGED (base: main): New u2
No open PRs: finished watching."

respond 10 "" "$MERGED,$OLD"
expect "remembers events between runs" "No open PRs: finished watching."
