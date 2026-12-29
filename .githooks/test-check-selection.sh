#!/bin/sh
# test-check.sh reads this file: the names not set here are set there.
# shellcheck disable=SC2154

: "${tmp:?test-check.sh reads this file, so run that one}"
branch_before_selection=$(git branch --show-current)
git checkout --quiet -b selection
git update-ref refs/remotes/origin/main HEAD
echo differs >tracked.txt
git commit --quiet --message differs tracked.txt
export HOOK_LOG="$tmp/hooks.log"

plain_test_run='test -c Release --no-build --no-progress --no-ansi'
jira_classes='Starter.Tests.Jira*'
other_tool_classes='Starter.Tests.PrStatusTests Starter.Tests.CheckOpenPrsTests Starter.Tests.WaitJobTests'
other_tool_classes="$other_tool_classes Starter.Tests.ToolFolderTests"
skipped_hooks='test-check.sh test-select-tests.sh test-pre-push.sh'
skipped_tools='model-bench jira pr-status check-open-prs wait-job tool-folders'

run_selection() {
  : >"$HOOK_LOG"
  rm -f "$UV_MARK"
  run_as_is green
  expect_pass "$1"
}
expect_skipped_line() {
  grep -qxF -- "Skipped, same as origin/main: $2" "$tmp/out" || fail "$1: want these skipped: $2"
}
expect_hooks_run() {
  [ "$(sort "$HOOK_LOG" | tr '\n' ' ')" = "$2" ] || fail "$1: want to run '$2', got $(cat "$HOOK_LOG")"
}
expect_test_run() {
  grep -qxF -- "$2" "$DOTNET_LOG" || fail "$1: dotnet did not get: $2"
}
filtered_test_run() {
  echo "$plain_test_run --filter-not-class $1 --ignore-exit-code 8"
}

run_selection 'no tool or hook differs'
expect_skipped_line 'no tool or hook differs' "$skipped_hooks test-block-merge.sh local-bridge $skipped_tools"
expect_hooks_run 'no tool or hook differs' ''
[ ! -f "$UV_MARK" ] || fail 'no tool or hook differs: Python tests ran'
expect_test_run 'no tool or hook differs' \
  "$(filtered_test_run "ModelBench.* Toolshed.* $jira_classes $other_tool_classes")"
[ "$(wc -c <"$tmp/out")" -le 200 ] || fail 'no tool or hook differs: more than 200 bytes'

write_script tests/new.sh 'true' 'cd /nowhere'
expect_finding 'a broken script beside skipped tests' tests/new.sh SC2164

mkdir -p tools/jira
echo changed >tools/jira/Jira.cs
run_selection 'the Jira tool differs'
expect_test_run 'the Jira tool differs' "$(filtered_test_run "ModelBench.* Toolshed.* $other_tool_classes")"
rm -r tools

mkdir -p tools/local-bridge
echo changed >tools/local-bridge/server.py
run_selection 'the local bridge differs'
[ -f "$UV_MARK" ] || fail 'the local bridge differs: want the Python tests'
expect_skipped_line 'the local bridge differs' "$skipped_hooks test-block-merge.sh $skipped_tools"
rm -r tools

echo '{}' >.claude/settings.json
run_selection 'the Claude settings differ'
expect_skipped_line 'the Claude settings differ' "$skipped_hooks local-bridge $skipped_tools"
expect_hooks_run 'the Claude settings differ' '.claude/hooks/test-block-merge.sh '
export BROKEN=.claude/hooks/test-block-merge.sh
run green
refuses 'a broken hook test beside skipped ones'
says 'FAIL mock'
unset BROKEN
rm .claude/settings.json

export CHECK_ALL_TESTS=yes
run_selection 'every test forced'
! grep -q '^Skipped' "$tmp/out" || fail 'every test forced: something was skipped'
expect_hooks_run 'every test forced' \
  '.claude/hooks/test-block-merge.sh .githooks/test-check.sh .githooks/test-pre-push.sh .githooks/test-select-tests.sh '
[ -f "$UV_MARK" ] || fail 'every test forced: want the Python tests'
expect_test_run 'every test forced' "$plain_test_run"
unset CHECK_ALL_TESTS

unset HOOK_LOG
git checkout --quiet "$branch_before_selection"
git branch --quiet --delete --force selection
git update-ref -d refs/remotes/origin/main
