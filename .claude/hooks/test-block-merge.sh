#!/bin/sh
set -u
hooks_folder=$(cd "$(dirname "$0")" && pwd) || exit 1
tmp=$(mktemp -d) || exit 1
trap 'rm -rf "$tmp"' EXIT
trap 'exit 1' INT TERM
has_failed=no
guard_path=$PATH

write_bash_call() { printf '{"tool_name":"Bash","tool_input":{"command":"%s"}}' "$1"; }

expect_status() {
  expected_status=$1 sentence=$2 call=$3
  actual_status=0
  printf '%s' "$call" |
    PATH=$guard_path sh "$hooks_folder/block-merge.sh" >/dev/null 2>"$tmp/message" || actual_status=$?
  if [ "$actual_status" != "$expected_status" ]; then
    echo "FAIL $sentence: want $expected_status, got $actual_status: $call"
    has_failed=yes
  fi
}

expect_allowed() { expect_status 0 "$1" "$2"; }

expect_refused() {
  expected_message=${3:-only the session in MERGE_COORDINATOR_SESSION}
  expect_status 2 "$1" "$2"
  if ! grep -qF -- "$expected_message" "$tmp/message"; then
    echo "FAIL $1: want the message '$expected_message', got '$(cat "$tmp/message")'"
    has_failed=yes
  fi
}

export CLAUDE_CODE_REMOTE_SESSION_ID=cse_A MERGE_COORDINATOR_SESSION=

while IFS= read -r command; do
  expect_refused 'a merge is refused' "$(write_bash_call "$command")"
done <<'COMMANDS'
gh pr merge 5
gh -R o/r pr merge 5
gh pr\tmerge 5
gh api -X PUT repos/o/r/pulls/5/merge
gh api -X PUT \"repos/o/r/pulls/$n/merge\"
gh api repos/o/r/pulls/5/ccr/auto_merge -X PUT
gh api repos/o/r/merges -f head=x
gh api graphql -f query=mergePullRequest
COMMANDS
expect_refused 'a merge tool is refused' '{"tool_name":"mcp__github__merge_pull_request"}'

while IFS= read -r command; do
  expect_refused 'a merge next to a read is refused' "$(write_bash_call "$command")"
done <<'COMMANDS'
gh pr view 5 --json mergeable && gh pr merge 5
gh pr view 5 --json mergeable\ngh pr merge 5
gh pr list --search is:merged; gh api -X PUT repos/o/r/pulls/5/merge
gh pr merge 5 --subject is:merged
COMMANDS

while IFS= read -r command; do
  expect_refused 'words of a merge outside a known read are refused' "$(write_bash_call "$command")"
done <<'COMMANDS'
gh pr edit 5 --add-label mergeable
gh pr edit 5 --add-label merged
gh pr view 5 --json mergeable_all
gh pr list -s merged
ls /x/merges
echo \"cwd\":\"gh pr merge 5\"
COMMANDS

while IFS= read -r command; do
  expect_allowed 'a command without a merge of a pull request goes through' "$(write_bash_call "$command")"
done <<'COMMANDS'
git merge origin/main
git push -u origin claude/merge-hook
gh api repos/o/r/pulls/5
gh api repos/o/r/pulls -f head=claude/merge-hook -f base=main
dotnet test
COMMANDS

while IFS= read -r command; do
  expect_allowed 'a read of what is merged or can be goes through' "$(write_bash_call "$command")"
done <<'COMMANDS'
gh pr view 5 --json mergeable
gh pr view 5 --json number,mergeStateStatus,title --jq .mergeStateStatus
gh pr view 5 --json=mergedAt,mergedBy,mergeCommit
gh pr view 5 --json autoMergeRequest,potentialMergeCommit
gh pr view 5 --json \"number,mergeable\"
gh pr view 5 --json 'mergeable'
gh pr list --search is:merged
gh pr list --search \"is:merged author:x\"
gh pr list --state merged
gh pr list --state=merged
COMMANDS

expect_allowed 'a folder named merges is not a merge' \
  '{"cwd":"/x/merges","tool_name":"Bash","tool_input":{"command":"ls"}}'
expect_allowed 'a transcript path is not a merge' \
  '{"transcript_path":"/gh pr merge/t.jsonl","tool_name":"Bash","tool_input":{"command":"ls"}}'
expect_allowed 'a description is not a merge' \
  '{"tool_name":"Bash","tool_input":{"command":"dotnet test","description":"Check \"gh pr merge\""}}'
expect_refused 'a merge in a folder named merges is refused' \
  '{"cwd":"/x/merges","tool_name":"Bash","tool_input":{"command":"gh pr merge 5"}}'

for broken_program in sed grep; do
  mkdir "$tmp/$broken_program"
  printf '#!/bin/sh\nexit 2\n' >"$tmp/$broken_program/$broken_program"
  chmod +x "$tmp/$broken_program/$broken_program"
  guard_path="$tmp/$broken_program:$PATH"
  expect_refused "a broken $broken_program refuses the call" "$(write_bash_call 'dotnet test')" \
    'the merge guard cannot search this call'
done
guard_path=$PATH

MERGE_COORDINATOR_SESSION=session_A
expect_allowed 'the coordinating session may merge' "$(write_bash_call 'gh pr merge 5')"
MERGE_COORDINATOR_SESSION=session_B
expect_refused 'another session may not merge' "$(write_bash_call 'gh pr merge 5')"
unset MERGE_COORDINATOR_SESSION
expect_allowed 'a command goes through without a coordinating session' "$(write_bash_call 'ls')"
expect_refused 'nobody merges without a coordinating session' "$(write_bash_call 'gh pr merge 5')"
unset CLAUDE_CODE_REMOTE_SESSION_ID
expect_allowed 'a command goes through without any session ID' "$(write_bash_call 'ls')"
expect_refused 'nobody merges without any session ID' "$(write_bash_call 'gh pr merge 5')"

hook_command=$(sed -n 's/.*"command": "\(.*\)" }\].*/\1/p' "$hooks_folder/../settings.json" | sed 's/\\"/"/g')
if [ -z "$hook_command" ] || ! CLAUDE_PROJECT_DIR=/nonexistent sh -c "$hook_command" </dev/null; then
  echo 'FAIL a missing guard script lets the call through'
  has_failed=yes
fi

if [ "$has_failed" = yes ]; then
  exit 1
fi
echo 'all pass'
