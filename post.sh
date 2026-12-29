#!/usr/bin/env bash
# Runs Presence.Posting.Console from source, with any parameters given.
set -euo pipefail

dotnet run --project Presence.Posting.Console/Presence.Posting.Console.csproj -- "$@"
