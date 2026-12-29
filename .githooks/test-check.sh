#!/bin/sh
set -u
# git prints one variable name per line: the split is meant.
for variable in $(git rev-parse --local-env-vars); do unset "$variable"; done
here=$(cd "$(dirname "$0")" && pwd)
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
export GIT_CONFIG_GLOBAL="$tmp/gitconfig" GIT_CONFIG_NOSYSTEM=1
git config --global user.name test
git config --global user.email test@localhost
failed=0

mkdir "$tmp/bin" "$tmp/work"
cat > "$tmp/bin/dotnet" <<'MOCK'
#!/bin/sh
echo "$*" >>"$DOTNET_LOG"
case " $* " in
  *' restore '*)
    case "$*" in *'-v q'*) ;; *) echo 'restore noise' ;; esac
    case "$MOCK $*" in
      'missing '*--locked-mode*) echo 'error NU1004: the lock file is out of date'; exit 1 ;;
      'leftover '*--force-evaluate*) echo changed >>tests/packages.lock.json ;;
      'beside '*--locked-mode*)
        : >"$MARKS/restore"
        "$AWAIT_MARK" shellcheck && "$AWAIT_MARK" test-pre-push.sh && "$AWAIT_MARK" test-block-merge.sh || exit 1 ;;
    esac ;;
  *' msbuild '*)
    case "$*" in *'-v:q'*'-clp:ErrorsOnly'*) ;; *) echo 'build noise' ;; esac
    [ "$MOCK" != build ] || { echo 'A.cs(2,3): error CS0103: missing'; exit 1; }
    [ "$MOCK" != interrupt ] || kill -INT "$PPID"
    [ "$MOCK" != beside ] || { : >"$MARKS/build"; "$AWAIT_MARK" test-check.sh || exit 1; } ;;
  *' build '*) echo 'build noise' ;;
  *' test '*)
    echo 'test noise: Test run summary'
    case $MOCK in
      edit) echo edited >tracked.txt ;;
      commit) echo edited >tracked.txt && git commit -qm edited tracked.txt ;;
      remove-extra) rm extra.txt ;;
      restore) git checkout -q -- tracked.txt ;;
    esac
    [ "$MOCK" != test ] || { echo 'failed Assert_probe'; echo 'Values differ'; exit 2; } ;;
esac
exit 0
MOCK
cat >"$tmp/bin/uv" <<'MOCK'
#!/bin/sh
: >"$UV_MARK"
MOCK
chmod +x "$tmp/bin/dotnet" "$tmp/bin/uv"
export PATH="$tmp/bin:$PATH" DOTNET_LOG="$tmp/dotnet.log" UV_MARK="$tmp/uv-ran"

cd "$tmp/work" || exit 1
git init -q
mkdir -p .githooks .claude/hooks tests
cp "$here/check" "$here/check-docs.sh" "$here/check-shell.sh" "$here/passed-check.sh" .githooks/
hook_tests='.githooks/test-pre-push.sh .claude/hooks/test-block-merge.sh .githooks/test-check.sh'
cat >"$tmp/hook-test" <<'MOCK'
#!/bin/sh
[ "$BROKEN" != "$0" ] || { echo "FAIL mock"; exit 1; }
name=${0##*/}
if [ "$MOCK" = beside ]; then
  [ "$name" != test-check.sh ] || [ -f "$MARKS/shellcheck-ended" ] || { echo 'FAIL before shellcheck'; exit 1; }
  echo "$0 starts"
  : >"$MARKS/$name"
  "$AWAIT_MARK" build || exit 1
  echo "$0 ends"
fi
if [ -n "${HOOK_SECONDS-}" ]; then
  : >"$MARKS/$name"
  sleep "$HOOK_SECONDS"
  : >"$MARKS/$name.ended"
fi
echo 'all pass'
MOCK
for hook_test in $hook_tests; do
  cp "$tmp/hook-test" "$hook_test"
done
echo '{}' >tests/packages.lock.json
echo base >tracked.txt
git add . && git commit -qm base

run() {
  git checkout -q -- .
  run_as_is "$1"
}
run_as_is() {
  : >"$DOTNET_LOG"
  MOCK=$1 sh .githooks/check >"$tmp/out" 2>&1
  got=$?
}
fail() { echo "FAIL $1"; cat "$tmp/out"; failed=1; }
refuses() { [ "$got" != 0 ] || fail "$1: want a refusal"; }
says() { grep -qF -- "$1" "$tmp/out" || fail "output lacks: $1"; }
ran() { grep -q -- "$1" "$DOTNET_LOG" || fail "dotnet did not get: $1"; }

run green
[ "$got" = 0 ] || fail 'green: want a pass'
[ "$(wc -c <"$tmp/out")" -le 200 ] || fail 'green: more than 200 bytes'
! grep -q noise "$tmp/out" || fail 'green: dotnet output shown'
[ -f "$UV_MARK" ] || fail 'green: want the Python tests'
ran '^msbuild .*-p:Configuration=Release'
ran '^test -c Release --no-build'

run build
refuses 'build error'
[ "$(grep -c 'error CS0103' "$tmp/out")" = 1 ] || fail 'build error: want the error once'
! grep -q '^test ' "$DOTNET_LOG" || fail 'build error: tests ran'

run test
refuses 'failing test'
says 'failed Assert_probe'
says 'Values differ'

run missing
refuses 'package missing'
says NU1004

run leftover
refuses 'package left over'
says tests/packages.lock.json
says 'commit the restored file'

for hook_test in $hook_tests; do
  export BROKEN="$hook_test"
  rm -f "$UV_MARK"
  run green
  refuses "broken $hook_test"
  says 'FAIL mock'
  ! grep -q '^test ' "$DOTNET_LOG" || fail "broken $hook_test: .NET tests ran"
  [ ! -f "$UV_MARK" ] || fail "broken $hook_test: Python tests ran"
done

unset BROKEN

write_script() {
  script=$1
  shift
  printf '%s\n' "$@" >"$script"
}
write_crlf_script() {
  script=$1
  shift
  printf '%s\r\n' "$@" >"$script"
}
expect_finding() {
  case_name=$1 script=$2 code=$3
  run green
  refuses "$case_name"
  says "$script:2:"
  says "$code"
  ! grep -q '^test ' "$DOTNET_LOG" || fail "$case_name: tests ran"
  rm "$script"
}
expect_pass() {
  [ "$got" = 0 ] || fail "$1: want a pass"
}

write_script 'tests/a b.sh' '#!/bin/sh' 'cd /nowhere'
expect_finding 'a new script with a space in its name' 'tests/a b.sh' SC2164
write_script .githooks/probe '#!/usr/bin/env bash' 'cd /nowhere'
expect_finding 'a bash hook without an extension' .githooks/probe SC2164
write_script tests/probe '#!/bin/dash' 'cd /nowhere'
expect_finding 'a dash script without an extension' tests/probe SC2164
write_script tests/info.sh '#!/bin/sh' "echo '\$HOME'"
expect_finding 'a finding of severity info' tests/info.sh SC2016

write_script tests/new.sh 'true' 'cd /nowhere'
expect_finding 'a new .sh file without a shebang' tests/new.sh SC2164
write_script tests/tracked.sh 'true' 'cd /nowhere'
git add tests/tracked.sh
expect_finding 'a tracked .sh file without a shebang' tests/tracked.sh SC2164
git rm -q --cached tests/tracked.sh

for setting in color.ui=always grep.column=true submodule.recurse=true; do
  git config --global "${setting%=*}" "${setting#*=}"
  write_script tests/probe '#!/bin/sh' 'cd /nowhere'
  expect_finding "a hook with $setting in the git settings" tests/probe SC2164
  git config --global --unset "${setting%=*}"
done

# Windows allows no such file name, so a mock git prints it.
mkdir "$tmp/quoting"
cat >"$tmp/quoting/git" <<'MOCK'
#!/bin/sh
case " $* " in
  *' ls-files '*) printf '%s\n' '"tests/a\"b.sh"' ;;
  *) exec "$REAL_GIT" "$@" ;;
esac
MOCK
chmod +x "$tmp/quoting/git"
REAL_GIT=$(command -v git)
export REAL_GIT
path_without_mock_git=$PATH
PATH="$tmp/quoting:$PATH"
run green
PATH=$path_without_mock_git
refuses 'a name git can only print quoted'
says 'check-shell: cannot check'

records_folder=.git/passed-checks
forget_passes() { rm -rf "$records_folder"; }
expect_recorded() {
  case_name=$1 main_commit=$2
  record=$records_folder/$(git rev-parse 'HEAD^{tree}')-$main_commit
  [ -f "$record" ] || fail "$case_name: want a recorded pass"
  [ -n "$(find "$records_folder" -name 'code-*')" ] || fail "$case_name: want a recorded pass of the code"
}
expect_not_recorded() {
  case_name=$1
  [ -z "$(find "$records_folder" -type f 2>/dev/null)" ] || fail "$case_name: want no recorded pass"
}
check_checkout_as_is() {
  mock_case=${1:-green}
  forget_passes
  run_as_is "$mock_case"
}
check_clean_checkout() {
  mock_case=${1:-green}
  git checkout -q -- .
  check_checkout_as_is "$mock_case"
}

check_clean_checkout
expect_recorded 'a clean checkout' none

echo ignored.txt >>.git/info/exclude
echo x >ignored.txt
check_checkout_as_is
expect_recorded 'an ignored file' none
rm ignored.txt

echo changed >tracked.txt
check_checkout_as_is
expect_not_recorded 'a changed file'
git add tracked.txt
check_checkout_as_is
expect_not_recorded 'a staged file'
git reset -q --hard

echo x >extra.txt
check_checkout_as_is
expect_not_recorded 'an untracked file'
git config --global status.showUntrackedFiles no
check_checkout_as_is
expect_not_recorded 'an untracked file that git status hides'
git config --global --unset status.showUntrackedFiles
check_checkout_as_is remove-extra
expect_not_recorded 'an untracked file at the start only'

for mark in assume-unchanged skip-worktree; do
  git update-index "--$mark" tracked.txt
  echo changed >tracked.txt
  check_checkout_as_is
  expect_not_recorded "a file marked $mark"
  git update-index "--no-$mark" tracked.txt
  git checkout -q -- tracked.txt
done

echo changed >tracked.txt
check_checkout_as_is restore
expect_not_recorded 'a changed file at the start only'

check_clean_checkout edit
expect_not_recorded 'a file changed during the check'
git checkout -q -- tracked.txt
base_commit=$(git rev-parse HEAD)
check_clean_checkout commit
expect_not_recorded 'a commit during the check'
git reset -q --hard "$base_commit"

ahead_of_head=$(git commit-tree -p HEAD -m ahead 'HEAD^{tree}')
git update-ref refs/remotes/origin/main "$ahead_of_head"
check_clean_checkout
expect_not_recorded 'origin/main not in the checkout'
git update-ref refs/remotes/origin/main HEAD
check_clean_checkout
expect_recorded 'origin/main in the checkout' "$base_commit"
git update-ref -d refs/remotes/origin/main

for failure in build test; do
  check_clean_checkout
  run "$failure"
  refuses "$failure after a pass"
  expect_not_recorded "a failed $failure after a pass"
done

expect_no_code_record() {
  case_name=$1
  [ -z "$(find "$records_folder" -name 'code-*')" ] || fail "$case_name: want no recorded pass of the code"
}
echo text >README.md
git add README.md
git commit --quiet --message 'a document'
check_clean_checkout
echo 'other text' >README.md
git commit --quiet --message 'other text' README.md
run test
refuses 'a failed test after a pass with other text in a document'
expect_no_code_record 'a failed test after a pass with other text in a document'
git reset -q --hard "$base_commit"

check_docs() {
  forget_passes
  : >"$DOTNET_LOG"
  MOCK=$1 sh .githooks/check-docs.sh >"$tmp/out" 2>&1
  got=$?
}
check_docs green
[ "$got" = 0 ] || fail 'docs check: want a pass'
ran '^restore .*--locked-mode.* tests/Starter.Tests$'
ran '^test .*--project tests/Starter.Tests'
! grep --quiet --invert-match 'tests/Starter.Tests' "$DOTNET_LOG" || fail 'docs check: more than its project ran'
expect_not_recorded 'docs check'
for failure in missing test; do
  check_docs "$failure"
  refuses "docs check, $failure"
done

mkdir "$tmp/without-uv"
printf '#!/bin/sh\nexec "%s" "$@"\n' "$(command -v sh)" >"$tmp/without-uv/sh"
for tool in git grep rm sed; do
  printf '#!/bin/sh\nPATH="%s" exec "%s" "$@"\n' "$PATH" "$(command -v "$tool")" >"$tmp/without-uv/$tool"
done
cp "$tmp/bin/dotnet" "$tmp/without-uv/dotnet"
chmod +x "$tmp/without-uv"/*
check_clean_checkout
PATH="$tmp/without-uv" sh .githooks/check >"$tmp/out" 2>&1
got=$?
refuses 'a check without uv after a pass'
says 'No uv'
expect_not_recorded 'a check without uv after a pass'

forget_passes
: >"$DOTNET_LOG"
# Only bash goes on after a Ctrl-C the program handled; env makes it arrive also where INT is ignored.
MOCK=interrupt env --default-signal=INT bash .githooks/check >"$tmp/out" 2>&1
got=$?
refuses 'an interrupted check'
expect_not_recorded 'an interrupted check'

# shellcheck source=/dev/null
. "$here/test-check-side-by-side.sh"

mkdir -p "$tmp/mock-cache/shellcheck-v0.11.0"
cat >"$tmp/mock-cache/shellcheck-v0.11.0/shellcheck" <<'MOCK'
#!/bin/sh
[ "$MOCK" = beside ] || exit 0
: >"$MARKS/shellcheck"
"$AWAIT_MARK" restore && "$AWAIT_MARK" test-pre-push.sh && "$AWAIT_MARK" test-block-merge.sh || exit 1
: >"$MARKS/shellcheck-ended"
MOCK
cp "$tmp/mock-cache/shellcheck-v0.11.0/shellcheck" "$tmp/mock-cache/shellcheck-v0.11.0/shellcheck.exe"
chmod +x "$tmp/mock-cache/shellcheck-v0.11.0"/*
cache_of_computer=${XDG_CACHE_HOME-}
export XDG_CACHE_HOME="$tmp/mock-cache" AWAIT_MARK="$tmp/side-by-side/await-mark"

check_side_by_side beside
[ "$got" = 0 ] || fail 'all beside restore and build: want a pass'
for hook_test in .githooks/test-pre-push.sh .claude/hooks/test-block-merge.sh; do
  grep --after-context=1 --line-regexp --fixed-strings "$hook_test starts" "$tmp/out" |
    grep --quiet --line-regexp --fixed-strings "$hook_test ends" ||
    fail "$hook_test: want its output in one piece"
done

export HOOK_SECONDS=1
check_side_by_side build
refuses 'a build error beside the hook tests'
says 'error CS0103'
[ -f "$MARKS/test-pre-push.sh.ended" ] || fail 'a build error: want an end only after the hook tests'

forget_marks
forget_passes
# Long enough to still run at the Ctrl-C, and the check returns only after them.
export HOOK_SECONDS=5
# The inner bash expands them.
# shellcheck disable=SC2016
MOCK=green env --default-signal=INT bash -c '
  set -m
  sh .githooks/check &
  check_job=$!
  "$AWAIT_MARK" test-pre-push.sh && "$AWAIT_MARK" test-block-merge.sh && "$AWAIT_MARK" test-check.sh
  kill -INT -- "-$check_job"
  wait "$check_job"' >"$tmp/out" 2>&1
got=$?
refuses 'Ctrl-C during the hook tests'
expect_not_recorded 'Ctrl-C during the hook tests'
for hook_test in $hook_tests; do
  [ ! -f "$MARKS/${hook_test##*/}.ended" ] || fail "Ctrl-C: want $hook_test stopped"
done
unset HOOK_SECONDS
export XDG_CACHE_HOME="$cache_of_computer"

echo 'disable=SC2164' >.shellcheckrc
export SHELLCHECK_OPTS=--exclude=SC2164
write_script tests/settings.sh '#!/bin/sh' 'cd /nowhere'
expect_finding 'settings of the computer' tests/settings.sh SC2164
unset SHELLCHECK_OPTS
rm .shellcheckrc

echo tests/ignored.sh >>.git/info/exclude
write_script tests/ignored.sh '#!/bin/sh' 'cd /nowhere'
write_script tests/notes.md 'A code block:' '#!/bin/sh' 'cd /nowhere'
write_script tests/other '#!/usr/bin/env zsh' 'cd /nowhere'
write_script tests/gone.sh '#!/bin/sh'
git add tests/gone.sh
rm tests/gone.sh
run_as_is green
expect_pass 'an ignored file, a later shebang, another shell and a deleted script'
git rm -q --cached tests/gone.sh
rm tests/ignored.sh tests/notes.md tests/other

crlf_script() {
  write_crlf_script tests/crlf.sh '#!/bin/sh' 'true' "cat \\" '  /dev/null' 'cat <<END' 'text' 'END'
}
crlf_script
expect_finding 'carriage returns without core.autocrlf' tests/crlf.sh SC1017
git config --global core.autocrlf true
crlf_script
run green
expect_pass 'carriage returns with core.autocrlf'
rm tests/crlf.sh
write_crlf_script 'tests/a b.sh' '#!/bin/sh' 'cd /nowhere'
expect_finding 'a finding with core.autocrlf' 'tests/a b.sh' SC2164
git config --global --unset core.autocrlf

# These mocks need no zip and no xz, so the cases also run in Git's sh.
mkdir -p "$tmp/network" "$tmp/unpack/System32"
cat >"$tmp/network/uname" <<'MOCK'
#!/bin/sh
case $1 in
  -s) echo "$MOCK_SYSTEM" ;;
  -m) echo x86_64 ;;
esac
MOCK
cat >"$tmp/network/curl" <<'MOCK'
#!/bin/sh
for argument; do
  case $argument in https://*) echo "$argument" >>"$DOWNLOAD_LOG" ;; esac
done
while [ "$1" != --output ]; do shift; done
[ "$MOCK_NETWORK" != offline ] || exit 22
echo 'not shellcheck' >"$2"
MOCK
printf '%s\n' '#!/bin/sh' 'exit 1' >"$tmp/network/shellcheck"
cat >"$tmp/unpack/mock-shellcheck" <<'MOCK'
#!/bin/sh
echo "ran ${0##*/}" >>"$DOWNLOAD_LOG"
MOCK
cat >"$tmp/unpack/tar" <<'MOCK'
#!/bin/sh
while [ "$1" != --directory ]; do shift; done
mkdir "$2/shellcheck-v0.11.0"
cp "${0%/*}/mock-shellcheck" "$2/shellcheck-v0.11.0/shellcheck"
MOCK
cat >"$tmp/unpack/System32/tar.exe" <<'MOCK'
#!/bin/sh
[ "$*" = '-xf shellcheck-v0.11.0.zip shellcheck.exe' ] && [ -f "$2" ] || exit 1
cp "${0%/*}/../mock-shellcheck" shellcheck.exe
MOCK
printf '%s\n' '#!/bin/sh' 'exit 127' >"$tmp/unpack/unzip"
printf '%s\n' '#!/bin/sh' 'exit 0' >"$tmp/unpack/sha256sum"
chmod +x "$tmp/network"/* "$tmp/unpack"/mock-shellcheck "$tmp/unpack"/tar "$tmp/unpack"/unzip "$tmp/unpack"/sha256sum "$tmp/unpack/System32/tar.exe"
export DOWNLOAD_LOG="$tmp/download.log"
base_path=$PATH

use_empty_cache() {
  export XDG_CACHE_HOME="$tmp/cache $1" MOCK_SYSTEM="$2"
  : >"$DOWNLOAD_LOG"
}
expect_one_download() {
  download_case=$1 wanted_archive=$2 wanted_program=$3
  [ "$(grep -c '^https:' "$DOWNLOAD_LOG")" = 1 ] || fail "$download_case: want one download"
  grep -qx "https://github.com/koalaman/shellcheck/releases/download/v0.11.0/$wanted_archive" "$DOWNLOAD_LOG" ||
    fail "$download_case: want a download of $wanted_archive"
  [ "$(grep -cx "ran $wanted_program" "$DOWNLOAD_LOG")" = 2 ] ||
    fail "$download_case: want two runs of the downloaded $wanted_program"
}
expect_download() {
  case_name=$1 system=$2 archive=$3 program=$4
  use_empty_cache "$program" "$system"
  run green
  expect_pass "$case_name"
  run green
  expect_pass "$case_name, second run"
  expect_one_download "$case_name" "$archive" "$program"
}
expect_no_copy() {
  case_name=$1 system=$2 message=$3
  use_empty_cache "$case_name" "$system"
  run green
  refuses "$case_name"
  says "check-shell: $message"
  [ -z "$(find "$tmp" -path "$XDG_CACHE_HOME/*" -type f)" ] || fail "$case_name: a file is left in the cache"
}

PATH="$tmp/unpack:$tmp/network:$base_path"
expect_download 'the first use on Linux' Linux shellcheck-v0.11.0.linux.x86_64.tar.xz shellcheck
system_root=${SYSTEMROOT-}
export SYSTEMROOT="$tmp/unpack"
expect_download 'the first use on Windows' MINGW64_NT-10.0 shellcheck-v0.11.0.zip shellcheck.exe
SYSTEMROOT=$system_root
PATH="$tmp/network:$base_path"
expect_no_copy 'a wrong checksum' Linux 'wrong checksum'
export MOCK_NETWORK=offline
expect_no_copy 'a failed download' Linux 'cannot download'
expect_no_copy 'a system without a pinned shellcheck' Plan9 'no pinned shellcheck'
PATH=$base_path

[ "$failed" = 0 ] && echo "all pass"
exit "$failed"
