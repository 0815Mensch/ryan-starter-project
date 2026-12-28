#!/bin/sh
# A guard against mistakes, not against intent: it only looks for the words of a merge.
set -eu

merge_words='gh .*\bpr\b.*merge|pulls/[^/]*/merge|/merges|mergePullRequest|merge_pull_request|auto_?merge'
read_fields='mergeable|mergeStateStatus|mergedAt|mergedBy|mergeCommit|potentialMergeCommit|autoMergeRequest'
json_text='"([^"\\]|\\.)*"'
quotes="[\\\\\"']*"

refuse() {
  echo "Refused: $1" >&2
  exit 2
}

own_session=${CLAUDE_CODE_REMOTE_SESSION_ID:-}
own_session=${own_session##*_}
coordinator_session=${MERGE_COORDINATOR_SESSION:-}
coordinator_session=${coordinator_session##*_}
if [ -n "$own_session" ] && [ "$own_session" = "$coordinator_session" ]; then
  exit 0
fi

# Without g: a second key of the same name belongs to the tool's input.
searched_text=$(sed -E \
  -e "s/\"cwd\" *: *$json_text//" \
  -e "s/\"transcript_path\" *: *$json_text//" \
  -e "s/\"description\" *: *$json_text//" \
  -e 's/\bis:merged\b/ /g' \
  -e 's/--state[ =]merged\b/ /g' \
  -e "s/--json[ =]$quotes([A-Za-z]+,)*($read_fields)(,[A-Za-z]+)*\b/ /g" \
  -e "s/\.($read_fields)\b/ /g") || refuse 'the merge guard cannot search this call.'

grep_status=0
printf '%s\n' "$searched_text" | grep -Eiq "$merge_words" || grep_status=$?
case $grep_status in
  0) refuse 'only the session in MERGE_COORDINATOR_SESSION merges pull requests.
Not merging? Split the command or reword it; put long text in a file with the Write tool.' ;;
  1) exit 0 ;;
  *) refuse 'the merge guard cannot search this call.' ;;
esac
