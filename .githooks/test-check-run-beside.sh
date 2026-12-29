#!/bin/sh
# test-check.sh reads this file: the names not set here are set there or in test-check-side-by-side.sh.
# shellcheck disable=SC2154

: "${tmp:?test-check.sh reads this file, so run that one}"
cat >"$tmp/hook-test" <<'MOCK'
#!/bin/sh
name=${0##*/}
if [ "$MOCK" = beside ]; then
  [ "$name" != test-check.sh ] || [ -f "$MARKS/shellcheck-ended" ] || { echo 'FAIL before shellcheck'; exit 1; }
  [ "$name" != test-select-tests.sh ] || [ -f "$MARKS/test-check.sh.ended" ] ||
    { echo 'FAIL before the test of the check'; exit 1; }
  echo "$0 starts"
  : >"$MARKS/$name"
  "$AWAIT_MARK" build || exit 1
  echo "$0 ends"
  : >"$MARKS/$name.ended"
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
git commit --quiet --all --message 'hook tests that wait'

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
export XDG_CACHE_HOME="$tmp/mock-cache"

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

# Long enough to still run at the Ctrl-C.
export HOOK_SECONDS=5
interrupt_check green test-pre-push.sh test-block-merge.sh test-check.sh
refuses 'Ctrl-C during the hook tests'
expect_not_recorded 'Ctrl-C during the hook tests'
for hook_test in $hook_tests; do
  [ ! -f "$MARKS/${hook_test##*/}.ended" ] || fail "Ctrl-C: want $hook_test stopped"
done
unset HOOK_SECONDS
export XDG_CACHE_HOME="$cache_of_computer"
