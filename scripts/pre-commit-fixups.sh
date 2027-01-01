#!/usr/bin/env bash
# Adds an up to date docs/presence.schema.json to a commit that could change it. Other commits aren't slowed down.
#
# The schema is generated from a copy of what's staged. So it matches the commit, even if you only staged part of a file.
# Your copy of the schema is updated too, unless it has changes that you haven't staged.
#
# dev-qual's pre-commit hook runs this.
# Usage: scripts/pre-commit-fixups.sh
set -euo pipefail

cd "$(dirname "$0")/.."

SCHEMA="docs/presence.schema.json"
SOURCES=(
  "$SCHEMA"
  scripts/update-schema.sh
  Presence.SocialFormat.Lib/Config
  Presence.SocialFormat.Lib/Networks
  Presence.SocialFormat.Lib/Thread/Composition/SimpleThreadComposer.cs # the console's rules
  'Presence.Posting.Lib/Connections/*Account.cs'
  Presence.Posting.Lib.Tests/SchemaGenerator.cs
)
if git diff --cached --quiet -- "${SOURCES[@]}"; then exit 0; fi

if ! command -v dotnet >/dev/null; then
  echo "$SCHEMA may be out of date, as updating it needs the .NET SDK. CI will check it." >&2
  exit 0
fi

STAGED="$(mktemp -d)"
trap 'rm -rf "$STAGED"' EXIT
git checkout-index --all --prefix="$STAGED/"
# The build needs dev-qual, which is a submodule, so it isn't copied
rm -rf "$STAGED/dev-qual"
ln -s "$PWD/dev-qual" "$STAGED/dev-qual"

MinVerSkip=true "$STAGED/scripts/update-schema.sh" # the copy has no history to take a version from
if git diff --quiet -- "$SCHEMA"; then cp "$STAGED/$SCHEMA" "$SCHEMA"; fi
git update-index --add --cacheinfo "100644,$(git hash-object -w "$STAGED/$SCHEMA"),$SCHEMA"
