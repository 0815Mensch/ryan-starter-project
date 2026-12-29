#!/bin/sh
# The moved sections of coordinating-subagents keep their rules, and their pointers resolve.
set -eu
cd "$(dirname "$0")/.."
dir=.claude/skills/coordinating-subagents
skill=$dir/SKILL.md
fail=0
expect() { # file, fixed text
  grep -qF -- "$2" "$1" || { echo "missing in $1: $2" >&2; fail=1; }
}
for file in daily-check.md worker-environments.md; do
  [ -f "$dir/$file" ] || { echo "no $dir/$file" >&2; fail=1; }
done
expect "$skill" '### Comments on open pull requests'
expect "$skill" '## Worker environments'
expect "$skill" '](daily-check.md)'
expect "$skill" '](worker-environments.md)'
expect "$dir/daily-check.md" 'Only comments by the owner, a member or a collaborator of the repository count;'
expect "$dir/daily-check.md" 'A question-only comment goes to a small fresh session too,'
expect "$dir/worker-environments.md" 'Start a worker in the environment that blocks the tools its work does not use.'
expect "$dir/worker-environments.md" 'nothing is created or changed without that approval.'
expect "$dir/worker-environments.md" '[docs/wiki/setup.md](../../../docs/wiki/setup.md)'
[ -f docs/wiki/setup.md ] || { echo 'docs/wiki/setup.md does not resolve' >&2; fail=1; }
[ "$fail" = 0 ] || exit 1
echo 'coordinating-subagents: moved sections and links pass'
