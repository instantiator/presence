#!/usr/bin/env bash
# Reports activity on the repository's pull requests, until none are open.
# Run with --help for usage.
set -euo pipefail

usage() {
  cat << USAGE

Watches every open pull request, and prints one line for each new event:

- a PR opens, is merged, or is closed
- someone comments, reviews, or requests changes

Exits when no PRs are open. Events already printed are remembered between runs,
so a new run also reports whatever happened while nothing was watching.

Agents post from the maintainer's account, so their comments are recognised, and
left out, by the text "$AGENT_MARKER".

Usage: scripts/watch-prs.sh

    -h  --help        Prints this help message and exits

Environment:
    POLL_SECONDS      Time between checks (default: 60)

USAGE
}

# Agents start their PR comments with this (see AGENTS.md)
AGENT_MARKER="🤖 Claude Code:"

case "${1:-}" in
"") ;;
-h | --help) usage; exit 0 ;;
*) usage >&2; exit 1 ;;
esac
for tool in gh jq; do
  if ! command -v "$tool" >/dev/null; then
    echo "$tool is required: install it with brew, apt or winget" >&2
    exit 1
  fi
done

# Keys of the events already printed, shared by all worktrees and never committed.
# The header keeps the file from being empty, which the awk filter below relies on.
SEEN="$(git rev-parse --path-format=absolute --git-common-dir)/pr-events-seen"
[ -s "$SEEN" ] || echo "# Written by scripts/watch-prs.sh" > "$SEEN"

# ponytail: reads the newest 50 comments and reviews per PR, and the 20 most recently
# updated finished PRs. Paginate if more than that ever happens between two checks.
# shellcheck disable=SC2016 # $owner and $name are GraphQL variables
QUERY='query($owner: String!, $name: String!) {
  viewer { login }
  repository(owner: $owner, name: $name) {
    open: pullRequests(states: OPEN, first: 50) { nodes {
      number title url createdAt author { login }
      comments(last: 50) { nodes { id url body author { login } } }
      reviews(last: 50) { nodes { id url body state author { login }
        comments(last: 50) { nodes { id url body author { login } } } } }
    } }
    finished: pullRequests(states: [MERGED, CLOSED], first: 20, orderBy: {field: UPDATED_AT, direction: DESC}) {
      nodes { number title url state closedAt baseRefName }
    }
  }
}'

# Turns the response into "<PR number> TAB <event key> TAB <message>" lines.
# Pending reviews are the maintainer's unsubmitted drafts, so they're skipped.
# shellcheck disable=SC2016 # $me, $marker and $pr are jq variables
EVENTS='
def oneline: gsub("[[:cntrl:][:space:]]+"; " ") | if length > 300 then .[:300] + "…" else . end;
def who: .author.login // "ghost";
.data.viewer.login as $me
| def from_agent: who == $me and (.body | startswith($marker));
  def comment($pr): select(from_agent | not)
    | [$pr, .id, "PR #\($pr): comment from \(who): \(.body | oneline) \(.url)"];
  .data.repository
| (.open.nodes[] | .number as $pr
    | [$pr, "open-\($pr)", "PR #\($pr): open, by \(who): \(.title | oneline) \(.url)"],
      (.comments.nodes[] | comment($pr)),
      (.reviews.nodes[] | select(.state != "PENDING")
        | (select((.state != "COMMENTED" or .body != "") and (from_agent | not))
            | [$pr, .id, "PR #\($pr): review from \(who), \(.state): \(.body | oneline) \(.url)"]),
          (.comments.nodes[] | comment($pr)))),
  (.finished.nodes[] | .number as $pr
    | [$pr, "\(.state)-\($pr)-\(.closedAt)",
       "PR #\($pr): \(.state) (base: \(.baseRefName)): \(.title | oneline) \(.url)"])
| map(tostring) | join("\t")'

# Keeps events that haven't been printed. A finished PR only counts if it was seen open.
# shellcheck disable=SC2016 # $1 and $2 are awk fields
UNSEEN='
NR == FNR { seen[$1]; next }
$2 in seen { next }
$2 ~ /^(MERGED|CLOSED)-/ && !(("open-" $1) in seen) { next }
{ print }'

FAILURES=0
while true; do
  if RESPONSE="$(gh api graphql -F owner='{owner}' -F name='{repo}' -f query="$QUERY")" &&
    NEW="$(jq -r --arg marker "$AGENT_MARKER" "$EVENTS" <<<"$RESPONSE" | awk -F '\t' "$UNSEEN" "$SEEN" -)"; then
    FAILURES=0
    # Print before remembering: if interrupted, an event repeats rather than being lost
    if [ -n "$NEW" ]; then
      cut -f 3 <<<"$NEW"
      cut -f 2 <<<"$NEW" >> "$SEEN"
    fi
    if jq -e '.data.repository.open.nodes == []' <<<"$RESPONSE" >/dev/null; then
      echo "No open PRs: finished watching."
      exit 0
    fi
  else
    # One failed check is probably a blip. Report a run of them, once.
    FAILURES=$((FAILURES + 1))
    if [ "$FAILURES" -eq 5 ]; then
      echo "Can't read PRs from GitHub: 5 checks in a row have failed. Still trying."
    fi
  fi
  sleep "${POLL_SECONDS:-60}"
done
