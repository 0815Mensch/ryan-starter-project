#!/bin/sh
# shellcheck disable=SC2154

: "${tmp:?test-check.sh reads this file, so run that one}"
export HOOK_LOG="$tmp/part-hooks.log"

run_part() {
  part_name=$1
  forget_passes
  : >"$HOOK_LOG"
  rm -f "$UV_MARK"
  run_as_is green "$part_name"
}
print_test_classes() {
  sed -n 's/^test .* --filter-class \(.*\) --ignore-exit-code 8$/\1/p' "$DOTNET_LOG"
}

run_part rest
expect_pass 'the rest'
[ "$(wc -l <"$HOOK_LOG")" -eq 5 ] || fail 'the rest: want every hook test'
[ -f "$UV_MARK" ] || fail 'the rest: want the Python tests'
ran '^test .* --filter-not-class ModelBench\.\* Toolshed\.\* --ignore-exit-code 8$'
expect_not_recorded 'the rest'

run_part bench-builds
expect_pass 'the bench builds'
bench_build_classes=$(print_test_classes)
[ -n "$bench_build_classes" ] || fail 'the bench builds: want only some classes'

run_part bench
expect_pass 'the bench'
[ "$(print_test_classes)" = "ModelBench.* Toolshed.* --filter-not-class $bench_build_classes" ] ||
  fail 'the bench: want every other class of the model benchmark'
[ ! -s "$HOOK_LOG" ] || fail 'the bench: hook tests ran'
[ ! -f "$UV_MARK" ] || fail 'the bench: Python tests ran'
expect_not_recorded 'the bench'

run_part benhc
refuses 'an unknown part'
parts_in_ci=$(sed -n 's/^ *part: \[\(.*\)\]$/\1/p' "$here/../.github/workflows/ci.yml")
says "unknown part 'benhc': want $parts_in_ci or nothing"
[ ! -s "$DOTNET_LOG" ] || fail 'an unknown part: dotnet ran'

unset HOOK_LOG
