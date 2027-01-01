#!/usr/bin/env bash
# Writes docs/presence.schema.json, the JSON schema for configuration files, from the settings in the code.
#
# The pre-commit hook runs this if you change them: see pre-commit-fixups.sh.
# Usage: scripts/update-schema.sh
set -euo pipefail

cd "$(dirname "$0")/.."

touch docs/presence.schema.json # the build fails if it's missing
UPDATE_SCHEMA_PATH="$PWD/docs/presence.schema.json" \
  dotnet test Presence.Posting.Lib.Tests --nologo --verbosity quiet --filter "FullyQualifiedName~Schema_IsUpToDate"
