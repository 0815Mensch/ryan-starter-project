#!/bin/sh
set -u
# git prints one variable name per line: the split is meant.
for variable in $(git rev-parse --local-env-vars); do unset "$variable"; done
here=$(cd "$(dirname "$0")" && pwd)
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
trap 'exit 1' INT TERM
export GIT_CONFIG_GLOBAL="$tmp/gitconfig" GIT_CONFIG_NOSYSTEM=1
git config --global user.name test
git config --global user.email test@localhost
failed=0

mkdir "$tmp/bin" "$tmp/marks" "$tmp/work"
cat >"$tmp/bin/await-mark" <<'MOCK'
#!/bin/sh
tries=0
while [ ! -f "$MARKS/$1" ]; do
  tries=$((tries + 1))
  [ "$tries" -le 100 ] || exit 1
  sleep 0.1
done
MOCK
cat >"$tmp/bin/dotnet" <<'MOCK'
#!/bin/sh
[ "$1" = test ] || exit 0
: >"$MARKS/dotnet-started"
case $MOCK in
  both-pass) await-mark python-started ;;
  dotnet-fails) echo 'failed Assert_probe'; exit 2 ;;
  ctrl-c) sleep 2; : >"$MARKS/dotnet-survived" ;;
esac
MOCK
cat >"$tmp/bin/uv" <<'MOCK'
#!/bin/sh
: >"$MARKS/python-started"
case $MOCK in
  both-pass) await-mark dotnet-started ;;
  dotnet-fails) sleep 1; : >"$MARKS/python-ended" ;;
  python-fails) echo 'FAIL: test_probe'; exit 1 ;;
  ctrl-c) sleep 2; : >"$MARKS/python-survived" ;;
esac
MOCK
chmod +x "$tmp/bin"/*
export PATH="$tmp/bin:$PATH" MARKS="$tmp/marks"

cd "$tmp/work" || exit 1
git init -q
mkdir -p .githooks .claude/hooks
cp "$here/check" "$here/passed-check.sh" .githooks/
for script in check-shell.sh test-pre-push.sh test-check.sh test-check-side-by-side.sh; do
  : >".githooks/$script"
done
: >.claude/hooks/test-block-merge.sh
git add . && git commit -qm base

forget_last_run() { rm -rf "${MARKS:?}"/* .git/passed-checks; }
run_check() {
  forget_last_run
  MOCK=$1 sh .githooks/check >"$tmp/out" 2>&1
  got=$?
}
# Ctrl-C reaches every process of the terminal's group: bash gives the check a group of its own.
interrupt_check() {
  forget_last_run
  # The inner bash expands them. Its note about the ended job goes to the output too.
  # shellcheck disable=SC2016
  MOCK=ctrl-c env --default-signal=INT bash -c '
    set -m
    sh .githooks/check &
    check_job=$!
    await-mark dotnet-started && await-mark python-started
    kill -INT -- "-$check_job"
    wait "$check_job"' >"$tmp/out" 2>&1
  got=$?
  # Longer than the mocks sleep: one that lives on has left its mark by then.
  sleep 3
}
fail() { echo "FAIL $1"; cat "$tmp/out"; failed=1; }
refuses() { [ "$got" != 0 ] || fail "$1: want a refusal"; }
says() { grep -qF -- "$1" "$tmp/out" || fail "output lacks: $1"; }
expect_no_recorded_pass() {
  [ -z "$(find .git/passed-checks -type f 2>/dev/null)" ] || fail "$1: want no recorded pass"
}

run_check both-pass
[ "$got" = 0 ] || fail 'both pass: want a pass'
[ -n "$(find .git/passed-checks -type f 2>/dev/null)" ] || fail 'both pass: want a recorded pass'

run_check dotnet-fails
refuses 'a failing dotnet test'
says 'failed Assert_probe'
[ -f "$MARKS/python-ended" ] || fail 'a failing dotnet test: want an end only after the Python tests'
expect_no_recorded_pass 'a failing dotnet test'

run_check python-fails
refuses 'a failing Python test'
says 'FAIL: test_probe'
expect_no_recorded_pass 'a failing Python test'

interrupt_check
refuses 'Ctrl-C'
[ ! -f "$MARKS/dotnet-survived" ] || fail 'Ctrl-C: want dotnet test stopped'
[ ! -f "$MARKS/python-survived" ] || fail 'Ctrl-C: want the Python tests stopped'
expect_no_recorded_pass 'Ctrl-C'

[ "$failed" = 0 ] && echo "all pass"
exit "$failed"
