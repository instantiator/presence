#!/usr/bin/env bash
# Builds the command line tools for each operating system into ./release
set -euo pipefail

# Publishes one tool: publish <app-name> <os> <self-contained> <output-directory>
publish() {
  mkdir -p "$4"
  dotnet publish "$1/$1.csproj" \
    -c Release \
    --os "$2" \
    --arch x64 \
    /p:PublishSingleFile=true \
    /p:CopyOutputSymbolsToPublishDirectory=true \
    --self-contained "$3" \
    --output "$4"
  chmod +x "$4/$1"*
}

rm -rf release
for APP_NAME in Presence.SocialFormat.Console Presence.Posting.Console; do
  for OS in win linux osx; do
    publish "$APP_NAME" "$OS" false "release/$OS-x64"
    publish "$APP_NAME" "$OS" true "release/$OS-x64/self-contained"
  done
done
