#!/usr/bin/env bash
# Builds the solution. Any parameters are passed to `dotnet build`.
set -euo pipefail

dotnet build "$@"
