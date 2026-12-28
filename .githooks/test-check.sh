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
    esac ;;
  *' msbuild '*)
    case "$*" in *'-v:q'*'-clp:ErrorsOnly'*) ;; *) echo 'build noise' ;; esac
    [ "$MOCK" != build ] || { echo 'A.cs(2,3): error CS0103: missing'; exit 1; } ;;
  *' build '*) echo 'build noise' ;;
  *' test '*)
    echo 'test noise: Test run summary'
    [ "$MOCK" != test ] || { echo 'failed Assert_probe'; echo 'Values differ'; exit 2; } ;;
esac
exit 0
MOCK
printf '#!/bin/sh\n' >"$tmp/bin/uv"
chmod +x "$tmp/bin/dotnet" "$tmp/bin/uv"
export PATH="$tmp/bin:$PATH" DOTNET_LOG="$tmp/dotnet.log"

cd "$tmp/work" || exit 1
git init -q
mkdir -p .githooks .claude/hooks tests
cp "$here/check" "$here/check-shell.sh" .githooks/
hook_tests='.githooks/test-pre-push.sh .claude/hooks/test-block-merge.sh .githooks/test-check.sh'
for t in $hook_tests; do
  # The mock expands them when it runs.
  # shellcheck disable=SC2016
  printf '%s\n' '#!/bin/sh' '[ "$BROKEN" != "$0" ] || { echo "FAIL mock"; exit 1; }; echo "all pass"' >"$t"
done
echo '{}' >tests/packages.lock.json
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

for t in $hook_tests; do
  export BROKEN="$t"
  run green
  refuses "broken $t"
  says 'FAIL mock'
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
  [ ! -s "$DOTNET_LOG" ] || fail "$case_name: dotnet ran"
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
