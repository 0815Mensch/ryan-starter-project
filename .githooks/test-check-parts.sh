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
ran '^msbuild .*-p:RunAnalyzers=true'
[ "$(wc -l <"$HOOK_LOG")" -eq 5 ] || fail 'the rest: want every hook test'
[ -f "$UV_MARK" ] || fail 'the rest: want the Python tests'
ran '^test .* --filter-not-class ModelBench\.\* Toolshed\.\* --ignore-exit-code 8$'
expect_not_recorded 'the rest'

run_part bench-builds
expect_pass 'the bench builds'
ran '^msbuild .*-p:RunAnalyzers=false'
bench_build_classes=$(print_test_classes)
[ -n "$bench_build_classes" ] || fail 'the bench builds: want only some classes'

run_part bench-graders
expect_pass 'the bench graders'
ran '^msbuild .*-p:RunAnalyzers=false'
bench_grader_classes=$(print_test_classes)
[ -n "$bench_grader_classes" ] || fail 'the bench graders: want only some classes'

run_part bench
expect_pass 'the bench'
ran '^msbuild .*-p:RunAnalyzers=false'
[ "$(print_test_classes)" = "ModelBench.* Toolshed.* --filter-not-class $bench_build_classes $bench_grader_classes" ] ||
  fail 'the bench: want every other class of the model benchmark'
[ ! -s "$HOOK_LOG" ] || fail 'the bench: hook tests ran'
[ ! -f "$UV_MARK" ] || fail 'the bench: Python tests ran'
expect_not_recorded 'the bench'

run_part benhc
refuses 'an unknown part'
parts_in_ci=$(sed -n 's/^ *part: \[\(.*\)\]$/\1/p' "$here/../.github/workflows/ci.yml")
says "unknown part 'benhc': want $parts_in_ci or nothing"
[ ! -s "$DOTNET_LOG" ] || fail 'an unknown part: dotnet ran'

skip_guard="if: steps.bench.outputs.skipped != 'model-bench'"
ci_file=$here/../.github/workflows/ci.yml
grep -A1 -x '      - id: bench' "$ci_file" | grep -qx "        if: matrix.part != 'rest'" ||
  fail 'CI: want a step that may skip only the parts of the model benchmark'
unguarded_steps=$(awk -v guard="$skip_guard" '
  /^  [a-z]/ { after_decision = 0 }
  /^      - id: bench$/ { after_decision = 1; next }
  after_decision && /^      - / { steps++; if (!index($0, guard)) print }
  END { if (!steps) print "no step follows the decision" }
' "$ci_file")
[ -z "$unguarded_steps" ] || fail "CI: a skipping part still runs: $unguarded_steps"
while IFS= read -r wiring_line; do
  grep -qxF -- "$wiring_line" "$ci_file" || fail "CI: the decision to skip lacks: $wiring_line"
done <<'EOF'
          fetch-depth: 2
          CHECK_BENCH_PR_HEAD: ${{ github.base_ref == 'main' && github.event.pull_request.head.sha || '' }}
          skipped=$(sh .githooks/select-tests.sh)
          echo "skipped=$skipped" | tee -a "$GITHUB_OUTPUT"
EOF

unset HOOK_LOG
