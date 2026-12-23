#!/bin/sh
# A guard against mistakes, not against intent: it only looks for the words of a merge.
own=${CLAUDE_CODE_REMOTE_SESSION_ID##*_}
[ -n "$own" ] && [ "$own" = "${MERGE_COORDINATOR_SESSION##*_}" ] && exit 0

words='gh .*\bpr\b.*merge|pulls/[^/]*/merge|/merges|mergePullRequest|merge_pull_request|auto_?merge'
# The description of a command is not part of it.
if sed -E 's/"description" *: *"([^"\\]|\\.)*"//' | grep -Eiq "$words"; then
  echo 'Refused: only the session in MERGE_COORDINATOR_SESSION merges pull requests.' >&2
  echo 'Not merging? Split the command or reword it; put long text in a file with the Write tool.' >&2
  exit 2
fi
exit 0
