#!/bin/sh
set -u
# git prints one variable name per line: the split is meant.
for variable in $(git rev-parse --local-env-vars); do unset "$variable"; done
unset CHECK_ALL_TESTS CHECK_BENCH_PR_HEAD
here=$(cd "$(dirname "$0")" && pwd)
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
trap 'exit 1' INT TERM
export GIT_CONFIG_GLOBAL="$tmp/gitconfig" GIT_CONFIG_NOSYSTEM=1
git config --global user.name test
git config --global user.email test@localhost
git config --global init.defaultBranch main
failed=0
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
  Directory.Build.props
  Starter.slnx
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

expect_skipped() {
  case_name=$1 wanted=$2
  got_status=0
  got=$(sh "$here/select-tests.sh" 2>"$tmp/errors") || got_status=$?
  if [ "$got_status" != 0 ] || [ "$got" != "$wanted" ]; then
    echo "FAIL $case_name: want '$wanted', got status $got_status and '$got'"
    cat "$tmp/errors"
    failed=1
  fi
}
expect_every_test_due() { expect_skipped "$1" ''; }
expect_due() {
  due_case=$1
  shift
  due_tests=" $* "
  skipped=
  # Split on purpose: one word per test.
  for test_name in $all_tests; do
    case $due_tests in
      *" $test_name "*) ;;
      *) skipped="$skipped${skipped:+ }$test_name" ;;
    esac
  done
  expect_skipped "$due_case" "$skipped"
}
write_file() {
  written_file=$1 content=${2:-changed}
  mkdir -p "$(dirname "$written_file")"
  echo "$content" >"$written_file"
}
commit_all() {
  message=$1
  git add --all
  git commit --quiet --message "$message"
}
return_to_main_files() {
  git checkout --quiet --force topic
  git reset --quiet --hard origin/main
  git clean --quiet --force -d -x
}
expect_due_for() {
  file=$1
  shift
  return_to_main_files
  write_file "$file"
  expect_due "$file differs" "$@"
}
# As GitHub checks out a pull request: its head merged into its base.
check_out_pull_request() {
  base=${1:-origin/main}
  git add --all
  git commit --quiet --allow-empty --message changed
  CHECK_BENCH_PR_HEAD=$(git rev-parse HEAD)
  export CHECK_BENCH_PR_HEAD
  git checkout --quiet --detach "$base"
  git merge --quiet --no-ff --no-edit "$CHECK_BENCH_PR_HEAD"
}
expect_pull_request_for() {
  file=$1 wanted=$2
  return_to_main_files
  write_file "$file"
  check_out_pull_request
  expect_skipped "a pull request that changes $file" "$wanted"
}

mkdir "$tmp/work" "$tmp/bin"
cd "$tmp/work" || exit 1
git init --quiet
write_file README.md base
write_file AGENTS.md base
write_file tools/jira/Jira.cs base
commit_all base
git update-ref refs/remotes/origin/main HEAD
git checkout --quiet -b topic

hook_tests='test-check.sh test-select-tests.sh test-pre-push.sh'
starter_tool_tests='jira pr-status check-open-prs wait-job tool-folders'
# The lists of names are split on purpose.
# shellcheck disable=SC2086
{
  expect_due_for .githooks/pre-push $hook_tests local-bridge model-bench check-open-prs
  expect_due_for .githooks/install $hook_tests model-bench check-open-prs
  expect_due_for .github/workflows/ci.yml test-check.sh model-bench
  expect_due_for .claude/hooks/test-block-merge.sh test-block-merge.sh model-bench
  expect_due_for .claude/settings.json test-block-merge.sh model-bench
  expect_due_for .claude/hooks/block-merge.sh test-block-merge.sh local-bridge model-bench
  expect_due_for tools/local-bridge/server.py local-bridge
  expect_due_for src/Starter.Core/Greeting.cs local-bridge
  expect_due_for .claude/skills/coding-guidelines/SKILL.md local-bridge model-bench tool-folders
  expect_due_for .claude/skills/writing-pr-descriptions/SKILL.md local-bridge model-bench tool-folders
  expect_due_for CLAUDE.md model-bench
  expect_due_for AGENTS.md model-bench
  expect_due_for tools/Directory.Build.props model-bench
  expect_due_for tools/model-bench/ModelBench/Program.cs model-bench
  expect_due_for tools/shared/GitHub.cs model-bench $starter_tool_tests
  expect_due_for tools/jira/Jira.cs jira
  expect_due_for tools/pr-status/PrStatus.cs model-bench pr-status tool-folders
  expect_due_for tools/check-open-prs/TreeCheck.cs check-open-prs tool-folders
  expect_due_for tools/wait-job/WaitJob.cs model-bench wait-job
  expect_due_for tests/Starter.Tests/JiraReadTests.cs $starter_tool_tests
  expect_due_for .claude/skills/debugging/SKILL.md model-bench tool-folders
  expect_due_for skills/debugging/SKILL.md tool-folders
  expect_due_for .agents/skills/debugging/SKILL.md tool-folders
  expect_due_for specs/pr-status/spec.md tool-folders
  expect_due_for specs/check-open-prs/spec.md tool-folders
  expect_due_for README.md
  expect_due_for 'docs/a note.md'
}

return_to_main_files
write_file tools/model-bench/README.md
expect_due 'the README of the model benchmark only'
return_to_main_files
write_file tools/model-bench/judge.md
expect_due 'a file of the model benchmark besides its README' model-bench
return_to_main_files
write_file tools/model-bench/template/README.md
expect_due 'a README in a subfolder of the model benchmark' model-bench
return_to_main_files
write_file tools/model-bench/README.md
write_file tools/model-bench/ModelBench/Program.cs
expect_due 'the README with another file of the model benchmark' model-bench
return_to_main_files
write_file tools/model-bench/README.md
write_file tools/shared/GitHub.cs
# Split on purpose: one word per test.
# shellcheck disable=SC2086
expect_due 'the README with a shared tool file' model-bench $starter_tool_tests

# Split on purpose: one word per file.
for file in $read_by_every_test; do
  return_to_main_files
  write_file "$file"
  expect_every_test_due "$file, which every test reads, differs"
done

return_to_main_files
write_file tools/jira/Jira.cs
expect_due 'an unstaged change' jira
git add --all
expect_due 'a staged change' jira
git commit --quiet --message changed
expect_due 'a committed change' jira
git checkout --quiet --detach
expect_due 'a detached HEAD' jira

return_to_main_files
echo ignored.txt >>.git/info/exclude
write_file tools/jira/ignored.txt
write_file README.md
expect_due 'an ignored file'

return_to_main_files
git rm --quiet tools/jira/Jira.cs
commit_all deleted
expect_due 'a deleted file' jira

return_to_main_files
mkdir -p tools/wait-job
git mv tools/jira/Jira.cs tools/wait-job/Jira.cs
commit_all renamed
expect_due 'a renamed file' model-bench jira wait-job

return_to_main_files
expect_every_test_due 'nothing differs from origin/main'

write_file README.md
CHECK_ALL_TESTS=''
export CHECK_ALL_TESTS
expect_due 'an empty CHECK_ALL_TESTS'
CHECK_ALL_TESTS=yes
expect_every_test_due 'CHECK_ALL_TESTS is set'
unset CHECK_ALL_TESTS

git checkout --quiet main
write_file README.md
expect_every_test_due 'a checkout of main'

return_to_main_files
write_file README.md
git update-ref -d refs/remotes/origin/main
expect_every_test_due 'no origin/main'
git update-ref refs/remotes/origin/main main

for mark in assume-unchanged skip-worktree; do
  return_to_main_files
  write_file tools/wait-job/WaitJob.cs
  git update-index "--$mark" README.md
  expect_every_test_due "a file marked $mark"
  git update-index "--no-$mark" README.md
done

# CI sets both.
CHECK_ALL_TESTS=yes
export CHECK_ALL_TESTS
# Split on purpose: one word per file.
for file in $read_by_every_test \
  tools/model-bench/ModelBench/Program.cs \
  tools/shared/GitHub.cs \
  tools/wait-job/WaitJob.cs \
  tools/pr-status/PrStatus.cs \
  tools/Directory.Build.props \
  tools/.editorconfig \
  tools/.globalconfig \
  tools/global.json \
  tools/nuget.config \
  tools/NuGet.config \
  tools/NuGet.Config \
  .claude/skills/new/SKILL.md \
  .githooks/install \
  .githooks/pre-push \
  .github/workflows/ci.yml \
  CLAUDE.md \
  AGENTS.md; do
  expect_pull_request_for "$file" ''
done
for file in README.md docs/note.md tools/jira/Jira.cs tools/model-bench/README.md .githooks/test-pre-push.sh; do
  expect_pull_request_for "$file" model-bench
done

return_to_main_files
git rm --quiet AGENTS.md
check_out_pull_request
expect_skipped 'a pull request that deletes a file the benchmark tests read' ''

return_to_main_files
mkdir docs
git mv AGENTS.md docs/AGENTS.md
check_out_pull_request
expect_skipped 'a pull request that renames a file the benchmark tests read' ''

return_to_main_files
write_file tools/shared/GitHub.cs
commit_all 'main moved on'
moved_main=$(git rev-parse HEAD)
git reset --quiet --hard origin/main
write_file README.md
check_out_pull_request "$moved_main"
expect_skipped 'only the base of the pull request changes a file the benchmark tests read' model-bench

git checkout --quiet --detach "$CHECK_BENCH_PR_HEAD"
expect_every_test_due 'the checkout is the head of the pull request alone'

return_to_main_files
write_file README.md
check_out_pull_request
CHECK_BENCH_PR_HEAD=$(git rev-parse origin/main)
expect_every_test_due 'the checkout has another head than the pull request'

return_to_main_files
check_out_pull_request
expect_every_test_due 'a pull request that changes no file'

return_to_main_files
write_file README.md
check_out_pull_request
CHECK_BENCH_PR_HEAD=''
expect_every_test_due 'an empty CHECK_BENCH_PR_HEAD leaves CHECK_ALL_TESTS in force'
unset CHECK_ALL_TESTS CHECK_BENCH_PR_HEAD

# Windows allows no file name that git quotes, so a mock git prints it.
cat >"$tmp/bin/git" <<'MOCK'
#!/bin/sh
for argument; do
  [ "$argument" != "${FAILING_GIT_ARGUMENT-}" ] || exit 128
  if [ "$argument" = "${QUOTING_GIT_ARGUMENT-}" ]; then
    printf '%s\n' '"docs/a\"b.md"'
    exit 0
  fi
done
exec "$REAL_GIT" "$@"
MOCK
chmod +x "$tmp/bin/git"
REAL_GIT=$(command -v git)
export REAL_GIT
PATH="$tmp/bin:$PATH"
return_to_main_files
write_file README.md
expect_due 'the mock git passes on'
export QUOTING_GIT_ARGUMENT=--others
expect_every_test_due 'a file name git can only print quoted'
unset QUOTING_GIT_ARGUMENT
# Without an untracked file, a lost list of changes would look like no difference.
write_file tools/jira/new.cs
for argument in --show-current --verify -v --name-only --others; do
  export FAILING_GIT_ARGUMENT="$argument"
  expect_every_test_due "git fails on $argument"
done
unset FAILING_GIT_ARGUMENT

return_to_main_files
write_file README.md
check_out_pull_request
expect_skipped 'the mock git passes on for a pull request' model-bench
export QUOTING_GIT_ARGUMENT=--name-only
expect_every_test_due 'a file name of a pull request git can only print quoted'
unset QUOTING_GIT_ARGUMENT
for argument in --verify --name-only; do
  export FAILING_GIT_ARGUMENT="$argument"
  expect_every_test_due "git fails on $argument for a pull request"
done
unset FAILING_GIT_ARGUMENT CHECK_BENCH_PR_HEAD

cd "$tmp" || exit 1
GIT_CEILING_DIRECTORIES=$tmp
export GIT_CEILING_DIRECTORIES
expect_every_test_due 'no repository'

[ "$failed" = 0 ] && echo "all pass"
exit "$failed"
