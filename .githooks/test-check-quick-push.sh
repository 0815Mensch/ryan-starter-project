#!/bin/sh
# test-check.sh reads this file: the names not set here are set there or in test-check-selection.sh.
# shellcheck disable=SC2154

: "${tmp:?test-check.sh reads this file, so run that one}"
branch_before_quick_push=$(git branch --show-current)
export HOOK_LOG="$tmp/quick-hooks.log"
os_of_computer=${OS-}
export OS=not-windows

# In capitals: the rename of a copied project must not reach these names.
starter_url=https://github.com/0815Mensch/ryan-starter-project
slow_tests='test-check.sh local-bridge model-bench jira pr-status check-open-prs wait-job tool-folders'
fast_hook_tests=$(printf '%s ' \
  .claude/hooks/test-block-merge.sh \
  .githooks/test-coordinating-subagents.sh \
  .githooks/test-pre-push.sh \
  .githooks/test-select-tests.sh)

check_push_to() {
  pushed_url=$1
  checked_part=${2-}
  forget_passes
  : >"$HOOK_LOG"
  rm -f "$UV_MARK"
  export CHECK_PUSH_URL="$pushed_url"
  run_as_is green "$checked_part"
  unset CHECK_PUSH_URL
}
expect_left_to_ci() {
  left_case=$1 wanted_names=$2
  expect_pass "$left_case"
  grep -qxF -- "Left to CI: $wanted_names" "$tmp/out" || fail "$left_case: want these left to CI: $wanted_names"
  expect_not_recorded "$left_case"
}
expect_nothing_left_to_ci() {
  kept_case=$1
  expect_pass "$kept_case"
  ! grep -q '^Left to CI' "$tmp/out" || fail "$kept_case: want nothing left to CI"
}
expect_whole_check() {
  whole_case=$1
  expect_nothing_left_to_ci "$whole_case"
  expect_hooks_run "$whole_case" "$every_hook_test"
  [ -f "$UV_MARK" ] || fail "$whole_case: want the Python tests"
  expect_test_run "$whole_case" "$plain_test_run"
}

for url in "$starter_url" "$starter_url.git/" \
  https://user:token@github.com/0815mensch/RYAN-STARTER-PROJECT.git \
  ssh://git@github.com/0815MENSCH/ryan-starter-project.git \
  git@github.com:0815Mensch/ryan-starter-project; do
  check_push_to "$url"
  expect_left_to_ci "a push to $url" "$slow_tests"
  expect_hooks_run "a push to $url" "$fast_hook_tests"
  [ ! -f "$UV_MARK" ] || fail "a push to $url: Python tests ran"
  expect_test_run "a push to $url" \
    "$(print_filtered_test_run "ModelBench.* Toolshed.* $jira_classes $other_tool_classes")"
  ran '^restore --locked-mode'
  ran '^msbuild '
  ! grep -q 'sees the push URL' "$DOTNET_LOG" || fail "a push to $url: the programs of the check see the URL"
done

for url in '' \
  https://github.com/someone/ryan-starter-project \
  https://github.com/0815Mensch/celesteEventMod \
  "$starter_url-copy" \
  "$starter_url/copy" \
  https://github.com.example.org/0815Mensch/ryan-starter-project \
  https://example.org/github.com/0815Mensch/ryan-starter-project \
  http://proxy@127.0.0.1:1/git/0815Mensch/ryan-starter-project \
  /srv/0815Mensch/ryan-starter-project; do
  check_push_to "$url"
  expect_whole_check "a push to '$url'"
done

export OS=Windows_NT
check_push_to "$starter_url"
expect_whole_check 'a push from Windows'
export OS=not-windows

export CHECK_ALL_TESTS=yes
check_push_to "$starter_url"
expect_whole_check 'a push with every test forced'
unset CHECK_ALL_TESTS

check_push_to "$starter_url" rest
expect_nothing_left_to_ci 'a part of the check'
expect_hooks_run 'a part of the check' "$every_hook_test"

export BROKEN=.githooks/test-pre-push.sh
check_push_to "$starter_url"
refuses 'a broken fast test of a push to the starter'
says 'FAIL mock'
unset BROKEN

git checkout --quiet -b quick-push
git update-ref refs/remotes/origin/main HEAD
mkdir -p tools/jira
echo changed >tools/jira/Jira.cs
check_push_to "$starter_url"
expect_left_to_ci 'one slow test due' jira
expect_skipped_line 'one slow test due' \
  "$skipped_hooks test-block-merge.sh local-bridge model-bench pr-status check-open-prs wait-job tool-folders"
rm -r tools

base_of_quick_push=$(git rev-parse HEAD)
echo text >note.md
git add note.md
git commit --quiet --message note
check_push_to "$starter_url"
expect_nothing_left_to_ci 'no slow test due'
expect_recorded 'no slow test due' "$base_of_quick_push"

export OS="$os_of_computer"
[ -n "$os_of_computer" ] || unset OS
unset HOOK_LOG
git checkout --quiet "$branch_before_quick_push"
git branch --quiet --delete --force quick-push
git update-ref -d refs/remotes/origin/main
