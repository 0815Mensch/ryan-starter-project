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
other_tool_classes=Starter.Tests.PrStatusTests
other_tool_classes="$other_tool_classes Starter.Tests.CheckOpenPrsTests"
other_tool_classes="$other_tool_classes Starter.Tests.WaitJobTests"
other_tool_classes="$other_tool_classes Starter.Tests.ToolFolderTests"
skipped_hooks='test-check.sh test-select-tests.sh test-pre-push.sh'
skipped_tools='model-bench jira pr-status check-open-prs wait-job tool-folders'

run_selection() {
  selection_case=$1
  : >"$HOOK_LOG"
  rm -f "$UV_MARK"
  run_as_is green
  expect_pass "$selection_case"
}
expect_skipped_line() {
  selection_case=$1 wanted_names=$2
  grep -qxF -- "Skipped, same as origin/main: $wanted_names" "$tmp/out" ||
    fail "$selection_case: want these skipped: $wanted_names"
}
expect_hooks_run() {
  selection_case=$1 wanted_hooks=$2
  [ "$(sort "$HOOK_LOG" | tr '\n' ' ')" = "$wanted_hooks" ] ||
    fail "$selection_case: want to run '$wanted_hooks', got $(cat "$HOOK_LOG")"
}
expect_test_run() {
  selection_case=$1 wanted_line=$2
  grep -qxF -- "$wanted_line" "$DOTNET_LOG" || fail "$selection_case: dotnet did not get: $wanted_line"
}
print_filtered_test_run() {
  left_out_classes=$1
  echo "$plain_test_run --filter-not-class $left_out_classes --ignore-exit-code 8"
}

run_selection 'no tool or hook differs'
expect_skipped_line 'no tool or hook differs' "$skipped_hooks test-block-merge.sh local-bridge $skipped_tools"
expect_hooks_run 'no tool or hook differs' '.githooks/test-coordinating-subagents.sh '
[ ! -f "$UV_MARK" ] || fail 'no tool or hook differs: Python tests ran'
expect_test_run 'no tool or hook differs' \
  "$(print_filtered_test_run "ModelBench.* Toolshed.* $jira_classes $other_tool_classes")"
[ "$(wc -c <"$tmp/out")" -le 200 ] || fail 'no tool or hook differs: more than 200 bytes'

write_script tests/new.sh 'true' 'cd /nowhere'
expect_finding 'a broken script beside skipped tests' tests/new.sh SC2164

mkdir -p tools/jira
echo changed >tools/jira/Jira.cs
run_selection 'the Jira tool differs'
expect_test_run 'the Jira tool differs' "$(print_filtered_test_run "ModelBench.* Toolshed.* $other_tool_classes")"
rm -r tools

mkdir -p tools/local-bridge
echo changed >tools/local-bridge/server.py
run_selection 'the local bridge differs'
[ -f "$UV_MARK" ] || fail 'the local bridge differs: want the Python tests'
expect_skipped_line 'the local bridge differs' "$skipped_hooks test-block-merge.sh $skipped_tools"
rm -r tools

echo '{}' >.claude/settings.json
run_selection 'the Claude settings differ'
expect_skipped_line 'the Claude settings differ' "$skipped_hooks local-bridge jira pr-status check-open-prs wait-job tool-folders"
expect_hooks_run 'the Claude settings differ' \
  '.claude/hooks/test-block-merge.sh .githooks/test-coordinating-subagents.sh '
export BROKEN=.claude/hooks/test-block-merge.sh
run green
refuses 'a broken hook test beside skipped ones'
says 'FAIL mock'
unset BROKEN
rm .claude/settings.json

export CHECK_ALL_TESTS=yes
run_selection 'every test forced'
! grep -q '^Skipped' "$tmp/out" || fail 'every test forced: something was skipped'
every_hook_test=$(printf '%s ' \
  .claude/hooks/test-block-merge.sh \
  .githooks/test-check.sh \
  .githooks/test-coordinating-subagents.sh \
  .githooks/test-pre-push.sh \
  .githooks/test-select-tests.sh)
expect_hooks_run 'every test forced' "$every_hook_test"
[ -f "$UV_MARK" ] || fail 'every test forced: want the Python tests'
expect_test_run 'every test forced' "$plain_test_run"
unset CHECK_ALL_TESTS

unset HOOK_LOG
git checkout --quiet "$branch_before_selection"
git branch --quiet --delete --force selection
git update-ref -d refs/remotes/origin/main
