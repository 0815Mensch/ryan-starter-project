#!/bin/sh
set -euf

all_tests='
  test-check.sh
  test-select-tests.sh
  test-pre-push.sh
  test-block-merge.sh
  local-bridge
  model-bench
  jira
  pr-status
  check-open-prs
  wait-job
  tool-folders
'
read_by_every_test='
  .githooks/check
  .githooks/select-tests.sh
  install.sh
  global.json
  Directory.*
  *.slnx
  nuget.config
  NuGet.config
  NuGet.Config
  .editorconfig
  .globalconfig
  .gitattributes
  .gitignore
  Analyzers.globalconfig
  CodeMetricsConfig.txt
  SonarLint.xml
'

# A file a test reads that is missing here lets the check skip that test.
list_inputs() {
  reading_test=$1
  starter_tool_inputs='tools/shared/* tests/Starter.Tests/*'
  case $reading_test in
    test-check.sh) printf '%s\n' '.githooks/* .github/workflows/ci.yml' ;;
    test-select-tests.sh | test-pre-push.sh) printf '%s\n' '.githooks/*' ;;
    test-block-merge.sh) printf '%s\n' '.claude/hooks/* .claude/settings.json' ;;
    local-bridge)
      printf '%s\n' \
        'tools/local-bridge/*' \
        '.claude/skills/coding-guidelines/*' \
        '.claude/skills/writing-pr-descriptions/*' \
        .githooks/pre-push \
        .claude/hooks/block-merge.sh \
        src/Starter.Core/Greeting.cs
      ;;
    model-bench)
      printf '%s\n' \
        'tools/model-bench/*' \
        'tools/shared/*' \
        'tools/wait-job/*' \
        'tools/pr-status/*' \
        'tools/Directory.*' \
        tools/.editorconfig \
        tools/.globalconfig \
        tools/global.json \
        tools/nuget.config \
        tools/NuGet.config \
        tools/NuGet.Config \
        '.claude/*' \
        .githooks/install \
        .githooks/pre-push \
        .github/workflows/ci.yml \
        CLAUDE.md \
        AGENTS.md
      ;;
    jira) printf '%s\n' "tools/jira/* $starter_tool_inputs" ;;
    pr-status) printf '%s\n' "tools/pr-status/* $starter_tool_inputs" ;;
    check-open-prs) printf '%s\n' "tools/check-open-prs/* .githooks/* $starter_tool_inputs" ;;
    wait-job) printf '%s\n' "tools/wait-job/* $starter_tool_inputs" ;;
    tool-folders)
      printf '%s\n' \
        'tools/pr-status/*' \
        'tools/check-open-prs/*' \
        "$starter_tool_inputs" \
        'skills/*' \
        '.claude/skills/*' \
        '.agents/skills/*' \
        'specs/pr-status/*' \
        'specs/check-open-prs/*'
      ;;
  esac
}

list_changed_files() {
  branch=$(git branch --show-current) || return 1
  [ "$branch" != main ] || return 1
  git rev-parse --verify --quiet refs/remotes/origin/main >/dev/null || return 1
  marked_files=$(git ls-files -v) || return 1
  ! printf '%s\n' "$marked_files" | grep --quiet '^[^H]' || return 1
  git -c core.quotePath=false diff --no-renames --name-only refs/remotes/origin/main -- || return 1
  git -c core.quotePath=false ls-files --others --exclude-standard
}

# For CI: GitHub checks out a pull request as a merge, so HEAD^2 is its head and HEAD^1 its base.
list_pull_request_files() {
  merged_head=$(git rev-parse --verify --quiet 'HEAD^2') || return 1
  [ "$merged_head" = "$CHECK_BENCH_PR_HEAD" ] || return 1
  git -c core.quotePath=false diff --no-renames --name-only 'HEAD^1' HEAD --
}

list_ignored_inputs() {
  reading_test=$1
  case $reading_test in
    model-bench) printf '%s\n' tools/model-bench/README.md ;;
  esac
}

matches_any() {
  matched_file=$1
  shift
  for pattern; do
    # The variable holds a pattern.
    # shellcheck disable=SC2254
    case $matched_file in
      $pattern) return 0 ;;
    esac
  done
  return 1
}

is_any_changed() {
  while IFS= read -r changed_file; do
    # Split on purpose: one word per pattern.
    # shellcheck disable=SC2086
    matches_any "$changed_file" $ignored_inputs && continue
    matches_any "$changed_file" "$@" && return 0
  done <"$changed_files"
  return 1
}

# CHECK_BENCH_PR_HEAD lets CI skip the benchmark tests alone, although it sets CHECK_ALL_TESTS.
if [ -n "${CHECK_BENCH_PR_HEAD-}" ]; then
  list_files=list_pull_request_files skippable_tests=model-bench
else
  [ -z "${CHECK_ALL_TESTS-}" ] || exit 0
  list_files=list_changed_files skippable_tests=$all_tests
fi
changed_files=$(mktemp)
trap 'rm -f "$changed_files"' EXIT
trap 'exit 1' INT TERM
"$list_files" >"$changed_files" || exit 0
[ -s "$changed_files" ] || exit 0
! grep --quiet '^"' "$changed_files" || exit 0

skipped_tests=
# The lists are split on purpose: one word per test or pattern.
for test_name in $skippable_tests; do
  inputs=$(list_inputs "$test_name")
  ignored_inputs=$(list_ignored_inputs "$test_name")
  # shellcheck disable=SC2086
  is_any_changed $read_by_every_test $inputs || skipped_tests="$skipped_tests${skipped_tests:+ }$test_name"
done
[ -z "$skipped_tests" ] || printf '%s\n' "$skipped_tests"
