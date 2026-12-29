#!/usr/bin/env bash
# Builds the NuGet packages for both libraries into ./nuget
set -euo pipefail

dotnet pack Presence.SocialFormat.Lib/Presence.SocialFormat.Lib.csproj --configuration Release --output nuget
dotnet pack Presence.Posting.Lib/Presence.Posting.Lib.csproj --configuration Release --output nuget
