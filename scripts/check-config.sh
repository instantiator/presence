#!/usr/bin/env bash
# Checks the JSON schema for configuration, the examples in config/, and the JSON in the documents.
# It needs pipx, and sometimes the internet, to download the validator.
# Usage: scripts/check-config.sh
set -euo pipefail

cd "$(dirname "$0")/.."

if ! command -v pipx >/dev/null; then
  echo "This needs pipx. Install it, eg. with: brew install pipx, or: sudo apt install pipx. See https://pipx.pypa.io" >&2
  exit 1
fi

check() {
  pipx run check-jsonschema==0.40.0 "$@"
}

TMP="$(mktemp -d)"
trap 'rm -rf "$TMP"' EXIT
cp docs/presence.schema.json config/*.example.json "$TMP"

# Save each ```json block to a file, named after its document and first line, so that errors say where to look
git ls-files -co --exclude-standard -- README.md docs | grep '\.md$' | while IFS= read -r document; do
  awk -v name="$TMP/${document//\//-}" '
    /^ *```json$/ { file = name "-line-" NR + 1 ".json"; next }
    /^ *```/ { file = "" }
    file { print > file }' "$document"
done

# These are threads, and what the posting tool prints, not configuration
for file in "$TMP"/*-line-*.json; do
  if grep -qE '"(message|Summaries|Notifications)":' "$file"; then rm "$file"; fi
done

cd "$TMP"
check --check-metaschema presence.schema.json
check --schemafile presence.schema.json ./*.example.json ./*-line-*.json
