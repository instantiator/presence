#!/usr/bin/env bash
# Builds the command line tools for each system, and zips them for a release, in ./release
set -euo pipefail

if ! command -v zip >/dev/null; then
  echo "zip is required: brew install zip / apt install zip" >&2
  exit 1
fi

# Publishes one tool: publish <app-name> <system> <self-contained> <output-directory>
publish() {
  dotnet publish "$1/$1.csproj" \
    -c Release \
    --os "${2%-*}" \
    --arch "${2#*-}" \
    -p:PublishSingleFile=true \
    -p:DebugType=embedded \
    -p:PublishDocumentationFiles=false \
    --self-contained "$3" \
    --output "$4"
}

rm -rf release
for SYSTEM in linux-x64 linux-arm64 osx-x64 osx-arm64 win-x64; do
  for APP_NAME in Presence.SocialFormat.Console Presence.Posting.Console; do
    publish "$APP_NAME" "$SYSTEM" false "release/$SYSTEM"
    publish "$APP_NAME" "$SYSTEM" true "release/standalone/$SYSTEM"
  done
  # Standalone tools, for most people
  zip -rj "release/Presence-$SYSTEM.zip" "release/standalone/$SYSTEM"
  # Compact tools for every system. NB. Older copies of the actions need this name, and these paths.
  zip -r release/Presence.zip "release/$SYSTEM"
done
