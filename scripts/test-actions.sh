#!/usr/bin/env bash
# Tests the shell code of the format-thread and post-thread actions, and the script that downloads their tools.
# Stand-ins replace the tools, the system and the internet.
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
  env NETWORKS=Console INPUT_FILE= INPUT_CONTENT= INPUT_FORMAT= OUTPUT_FORMAT= TITLE= THREAD= CONFIG= CONFIG_PATH= ALLOW_PARTIAL=false \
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

for format in JSON json Json; do
  run format-thread "$THREAD" 0 INPUT_FILE=post.md OUTPUT_FORMAT="$format"
  expect "format-thread outputs JSON on one line, for output-format: $format" "$(jq -c . <<< "$THREAD")" "$(format_response)"
done

run format-thread "$POST" 0 INPUT_FILE="my  post.md" OUTPUT_FORMAT=HR
expect "format-thread accepts formats other than JSON" 0 "$STATUS"
expect "format-thread keeps the lines of other formats" "$POST" "$(format_response)"
expect "format-thread passes on a file name with spaces" "my  post.md" "$(sed -n 4p parameters)"

expect "format-thread leaves out a title that isn't given" 0 "$(grep -c title parameters || true)"

run format-thread "$THREAD" 0 INPUT_FILE=post.md TITLE='- "Six" * \n'
expect "format-thread passes on a title unchanged" '--title=- "Six" * \n' "$(tail -1 parameters)"

run format-thread "$THREAD" 0 INPUT_FILE=post.md TITLE=$' Version 2\r\nis out\n'
expect "format-thread puts a title on one line" '--title=Version 2 is out' "$(tail -1 parameters)"

run format-thread "$THREAD" 0 INPUT_FILE=post.md TITLE=$' \n'
expect "format-thread leaves out a blank title" 0 "$(grep -c title parameters || true)"

CONFIG='{"TEST": {"Console": {"PrintPrefix": "*  >"}}}'
PATHS=$'my  settings.json\n\n  -secrets*.json\n'
run format-thread "$THREAD" 0 INPUT_FILE=post.md CONFIG="$CONFIG" CONFIG_PATH="$PATHS"
expect "format-thread gives the tool the config unchanged" "$CONFIG" "$(cat config)"
expect "format-thread keeps the config out of the parameters" 0 "$(grep -c PrintPrefix parameters || true)"
expect "format-thread passes on each config path, in order" $'--json-path=my  settings.json\n--json-path=-secrets*.json' "$(tail -2 parameters)"

run format-thread "$THREAD" 0 INPUT_FILE=post.md
expect "format-thread leaves out config that isn't given" "0 " "$(grep -c json-path parameters || true) $(cat config)"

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

for value in TRUE True false FALSE ""; do
  run post-thread "$SENT" 0 THREAD="$THREAD" ALLOW_PARTIAL="$value"
  expected=$([[ $value == [Tt]* ]] && echo --allow-partial || true)
  expect "post-thread accepts allow-partial: '$value'" "0 $expected" "$STATUS $(cat parameters)"
done

rm received
for value in yes 1 ture; do
  run post-thread "$SENT" 0 THREAD="$THREAD" ALLOW_PARTIAL="$value"
  expect "post-thread refuses allow-partial: '$value'" "1 allow-partial isn't valid. Use one of: true, false" "$STATUS $(cat log)"
done
expect "post-thread posts nothing if allow-partial isn't valid" "missing" "$([ -e received ] && echo found || echo missing)"

run post-thread "$SENT" 0 THREAD="$THREAD" CONFIG="$CONFIG" CONFIG_PATH="$PATHS" ALLOW_PARTIAL=true
expect "post-thread passes on each config path, in order" $'--allow-partial\n--json-path=my  settings.json\n--json-path=-secrets*.json' "$(cat parameters)"
expect "post-thread gives the tool both config and config-path" "$CONFIG" "$(cat config)"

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

# The download script's stand-ins are kept apart, so that nothing else uses them.
# curl keeps the address it's asked for, and gives the list of releases or a small zip.
mkdir -p fakes "release/linux-x64/self-contained" "release/win-x64/self-contained"
cat > fakes/uname << 'FAKE'
#!/usr/bin/env bash
case $1 in
-s) echo "$FAKE_OS" ;;
-m) echo "$FAKE_ARCH" ;;
-sm) echo "$FAKE_OS $FAKE_ARCH" ;;
esac
FAKE
cat > fakes/curl << 'FAKE'
#!/usr/bin/env bash
if [ "$2" != -o ]; then
  cat releases.json
elif [[ $4 == */0.3.4/* ]]; then
  echo "$4" > downloaded
  cp old.zip "$3"
else
  echo "$4" > downloaded
  cp new.zip "$3"
fi
FAKE
chmod +x fakes/*
for tool in Presence.SocialFormat.Console Presence.Posting.Console; do
  echo new | tee "$tool" > "$tool.exe"
  echo old | tee "release/linux-x64/self-contained/$tool" > "release/win-x64/self-contained/$tool.exe"
done
zip -q new.zip Presence.*
zip -qr old.zip release

# Lists releases, newest first: releases <version>:<asset>[,<asset>...]...
releases() {
  printf '%s\n' "$@" | jq -nR '[inputs | split(":") | .[0] as $tag | {tag_name: $tag, assets: (.[1] | split(",")
    | map({name: ., browser_download_url: "https://example.com/\($tag)/\(.)"}))}]' > releases.json
}

# Runs the download script: download <os> <architecture> [parameters...]
download() {
  local os=$1 arch=$2
  shift 2
  rm -rf downloaded target
  STATUS=0
  FAKE_OS=$os FAKE_ARCH=$arch PATH="$PWD/fakes:$PATH" \
    "$ROOT/download-latest-binaries.sh" --target-directory target "$@" > log 2>&1 || STATUS=$?
}

# The systems in a release from 0.4.0
ALL=Presence.zip,Presence-linux-x64.zip,Presence-linux-arm64.zip,Presence-osx-x64.zip,Presence-osx-arm64.zip,Presence-win-x64.zip

releases "0.4.0:$ALL"
while read -r os arch system; do
  download "$os" "$arch"
  expect "the script picks $system on $os $arch" "0 https://example.com/0.4.0/Presence-$system.zip" "$STATUS $(cat downloaded)"
done << 'SYSTEMS'
Linux x86_64 linux-x64
Linux aarch64 linux-arm64
Darwin x86_64 osx-x64
Darwin arm64 osx-arm64
MINGW64_NT-10.0 x86_64 win-x64
SYSTEMS
expect "the script extracts only the two tools" "Presence.Posting.Console.exe Presence.SocialFormat.Console.exe" "$(cd target && echo *)"

download Linux x86_64 --system osx-arm64
expect "the script uses --system instead, if given" "https://example.com/0.4.0/Presence-osx-arm64.zip" "$(cat downloaded)"
expect "the script makes the tools executable" yes "$([ -x target/Presence.Posting.Console ] && echo yes)"

releases "0.11.0-rc.1:$ALL" "0.9.0:$ALL" "0.10.0:$ALL"
download Linux aarch64
expect "the script picks the highest version, and ignores release candidates" "https://example.com/0.10.0/Presence-linux-arm64.zip" "$(cat downloaded)"

releases "0.5.0:Presence.zip" "0.4.0:$ALL"
download Linux aarch64
expect "the script skips a release that has no zip for the system yet" "https://example.com/0.4.0/Presence-linux-arm64.zip" "$(cat downloaded)"

releases "0.4.0:Presence.zip" "0.3.4:Presence.zip"
for os in Linux MINGW64_NT-10.0; do
  download "$os" x86_64
  expect "the script uses 0.3.4 for x64 on $os, if no release has a zip per system" \
    "0 https://github.com/instantiator/presence/releases/download/0.3.4/Presence.zip old" "$STATUS $(cat downloaded) $(cat target/Presence.Posting.Console*)"
done

download Darwin arm64
expect "the script explains that there are no binaries for the system" "1 No release has binaries for osx-arm64 yet." "$STATUS $(cat log)"

download FreeBSD amd64
expect "the script refuses a system it doesn't know" "1 There are no binaries for this system: FreeBSD amd64" "$STATUS $(head -1 log)"
