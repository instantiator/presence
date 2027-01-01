#!/usr/bin/env bash
# Checks the JSON schema for configuration, the examples in config/, and the JSON in the documents.
# It needs Node.js, and the internet the first time, to download the validator.
# Usage: scripts/check-config.sh
set -euo pipefail

cd "$(dirname "$0")/.."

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

# These are what the posting tool prints, not configuration
for file in "$TMP"/*-line-*.json; do
  if grep -qE '"(Summaries|Notifications)":' "$file"; then rm "$file"; fi
done

cd "$TMP"
npx --yes --prefer-offline ajv-cli@5.0.0 validate -s presence.schema.json -d '*.example.json' -d '*-line-*.json'
