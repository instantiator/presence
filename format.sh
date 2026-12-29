#!/usr/bin/env bash
# Runs Presence.SocialFormat.Console from source, with any parameters given.
set -euo pipefail

dotnet run --project Presence.SocialFormat.Console/Presence.SocialFormat.Console.csproj -- "$@"
