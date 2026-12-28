#!/usr/bin/env bash
# Starts work on a GitHub issue, in a git worktree of its own.
# Run with --help for usage.
set -euo pipefail

usage() {
  cat << USAGE

Starts work on a GitHub issue:

1. Creates a branch linked to the issue, from the latest main on GitHub
2. Checks it out in a new worktree, at .claude/worktrees/<issue-number>-<slug>
3. Copies local config (.env*) into the worktree, and fetches submodules
4. Moves the issue to In progress on the project board

Usage: scripts/start-issue.sh <issue-number> <slug>

    <issue-number>    The issue to work on, eg. 47
    <slug>            A few words for the branch name, eg. fix-workflows
    -h  --help        Prints this help message and exits

USAGE
}

case "${1:-}" in -h | --help) usage; exit 0 ;; esac
if [ $# -ne 2 ] || ! [[ "$1" =~ ^[0-9]+$ && "$2" =~ ^[a-z0-9][a-z0-9-]*$ ]]; then
  usage >&2
  exit 1
fi
if ! command -v gh >/dev/null; then
  echo "gh is required: brew install gh / apt install gh / winget install GitHub.cli" >&2
  exit 1
fi

ISSUE=$1
BRANCH="$1-$2"

# The main checkout holds the local config and all worktrees, even when this runs from another worktree
MAIN_CHECKOUT="$(dirname "$(git rev-parse --path-format=absolute --git-common-dir)")"
cd "$MAIN_CHECKOUT"
WORKTREE="$MAIN_CHECKOUT/.claude/worktrees/$BRANCH"
ISSUE_URL="$(gh issue view "$ISSUE" --json url --jq .url)"

# Branch on GitHub, so that it's linked to the issue and starts from the latest main
gh issue develop "$ISSUE" --name "$BRANCH" --base main
git fetch origin main "+refs/heads/$BRANCH:refs/remotes/origin/$BRANCH"
git worktree add --track -b "$BRANCH" "$WORKTREE" "origin/$BRANCH"

# Bring in what a fresh checkout lacks
for config in .env*; do
  if [ -f "$config" ]; then cp -p "$config" "$WORKTREE/"; fi
done
git -C "$WORKTREE" submodule update --init

# Adding an issue that's already on the board changes nothing
gh project item-add 1 --owner instantiator --url "$ISSUE_URL"
gh project item-edit 1 --owner instantiator --url "$ISSUE_URL" --field Status --value "In progress"

echo "Ready: $WORKTREE"
