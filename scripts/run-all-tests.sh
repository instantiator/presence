#!/usr/bin/env bash
# Runs every test that needs no accounts. `dev-qual/scripts/check.sh --comprehensive` runs this.
#
# NB. Never add the integration tests here, as they post to real accounts: see run-integration-tests.sh.
# Usage: scripts/run-all-tests.sh
set -euo pipefail

cd "$(dirname "$0")/.."

scripts/run-unit-tests.sh
scripts/test-watch-prs.sh
scripts/test-actions.sh
scripts/check-config.sh
