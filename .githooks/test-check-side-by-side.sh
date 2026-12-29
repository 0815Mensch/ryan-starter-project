#!/bin/sh
# test-check.sh reads this file: the names not set here are set there.
# shellcheck disable=SC2154

: "${tmp:?test-check.sh reads this file, so run that one}"
mkdir "$tmp/side-by-side" "$tmp/marks"
cat >"$tmp/side-by-side/await-mark" <<'MOCK'
#!/bin/sh
tries=0
while [ ! -f "$MARKS/$1" ]; do
  tries=$((tries + 1))
  [ "$tries" -le "$MARK_WAIT_TRIES" ] || exit 1
  sleep 0.1
done
MOCK
cat >"$tmp/side-by-side/dotnet" <<'MOCK'
#!/bin/sh
[ "$1" = test ] || exit 0
: >"$MARKS/dotnet-started"
case $MOCK in
  both-pass) await-mark python-started ;;
  dotnet-fails) echo 'failed Assert_probe'; exit 2 ;;
  ctrl-c) sleep "$MOCK_RUN_SECONDS"; : >"$MARKS/dotnet-survived" ;;
esac
MOCK
cat >"$tmp/side-by-side/uv" <<'MOCK'
#!/bin/sh
: >"$MARKS/python-started"
case $MOCK in
  both-pass) await-mark dotnet-started ;;
  dotnet-fails) sleep "$MOCK_RUN_SECONDS"; : >"$MARKS/python-ended" ;;
  python-fails) echo 'FAIL: test_probe'; exit 1 ;;
  ctrl-c) sleep "$MOCK_RUN_SECONDS"; : >"$MARKS/python-survived" ;;
esac
MOCK
chmod +x "$tmp/side-by-side"/*
export MARKS="$tmp/marks" MARK_WAIT_TRIES=100 MOCK_RUN_SECONDS=2 AWAIT_MARK="$tmp/side-by-side/await-mark"
path_without_side_by_side=$PATH
PATH="$tmp/side-by-side:$PATH"

forget_marks() { rm -rf "${MARKS:?}"/*; }
check_side_by_side() {
  forget_marks
  check_clean_checkout "$1"
}
interrupt_check() {
  mock_case=$1
  shift
  forget_marks
  forget_passes
  # The inner bash expands them.
  # shellcheck disable=SC2016
  MOCK=$mock_case env --default-signal=INT bash -c '
    set -m
    sh .githooks/check &
    check_job=$!
    for mark; do "$AWAIT_MARK" "$mark" || break; done
    kill -INT -- "-$check_job"
    wait "$check_job"' bash "$@" >"$tmp/out" 2>&1
  got=$?
}

check_side_by_side both-pass
[ "$got" = 0 ] || fail 'both test runs at once: want a pass'
expect_recorded 'both test runs at once' none

check_side_by_side dotnet-fails
refuses 'a failing dotnet test beside the Python tests'
says 'failed Assert_probe'
[ -f "$MARKS/python-ended" ] || fail 'a failing dotnet test: want an end only after the Python tests'
expect_not_recorded 'a failing dotnet test beside the Python tests'

check_side_by_side python-fails
refuses 'a failing Python test'
says 'FAIL: test_probe'
expect_not_recorded 'a failing Python test'

interrupt_check ctrl-c dotnet-started python-started
# A mock that lives on has left its mark by then.
sleep $((MOCK_RUN_SECONDS + 1))
refuses 'Ctrl-C'
[ ! -f "$MARKS/dotnet-survived" ] || fail 'Ctrl-C: want dotnet test stopped'
[ ! -f "$MARKS/python-survived" ] || fail 'Ctrl-C: want the Python tests stopped'
expect_not_recorded 'Ctrl-C'

PATH=$path_without_side_by_side
