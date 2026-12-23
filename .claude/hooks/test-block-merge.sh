#!/bin/sh
hook=$(dirname "$0")/block-merge.sh
failed=0

check() {
  printf '%s' "$2" | CLAUDE_CODE_REMOTE_SESSION_ID=cse_A MERGE_COORDINATOR_SESSION="$3" sh "$hook" >/dev/null 2>&1
  got=$?
  [ "$got" = "$1" ] || { echo "FAIL want $1 got $got: $2"; failed=1; }
}
bash_input() { printf '{"tool_name":"Bash","tool_input":{"command":"%s"}}' "$1"; }

for c in 'gh pr merge 5' 'gh -R o/r pr merge 5' 'gh pr\tmerge 5' \
  'gh api -X PUT repos/o/r/pulls/5/merge' 'gh api -X PUT \"repos/o/r/pulls/$n/merge\"' \
  'gh api repos/o/r/pulls/5/ccr/auto_merge -X PUT' 'gh api repos/o/r/merges -f head=x' \
  'gh api graphql -f query=mergePullRequest'
do check 2 "$(bash_input "$c")"; done
check 2 '{"tool_name":"mcp__github__merge_pull_request"}'

for c in 'git merge origin/main' 'git push -u origin claude/merge-hook' 'gh api repos/o/r/pulls/5' \
  'gh api repos/o/r/pulls -f head=claude/merge-hook -f base=main' 'dotnet test'
do check 0 "$(bash_input "$c")"; done

check 0 "$(bash_input 'gh pr merge 5')" session_A
check 2 "$(bash_input 'gh pr merge 5')" session_B

cmd=$(sed -n 's/.*"command": "\(.*\)" }\].*/\1/p' "$(dirname "$0")/../settings.json" | sed 's/\\"/"/g')
[ -n "$cmd" ] && CLAUDE_PROJECT_DIR=/nonexistent sh -c "$cmd" </dev/null || { echo "FAIL: missing script blocks"; failed=1; }

check 0 '{"tool_name":"Bash","tool_input":{"command":"dotnet test","description":"Check \"gh pr merge\""}}'

[ "$failed" = 0 ] && echo "all pass"
exit "$failed"
