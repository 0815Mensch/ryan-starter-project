#!/bin/sh
set -eu
repository=${1:-https://github.com/obra/superpowers}
reviewed=${2:-522986dabe61efd8bee711a6ffe30df679cf6195}

clone=$(mktemp -d)
trap 'rm -rf "$clone"' EXIT
git clone -q --bare --filter=blob:none "$repository" "$clone"
latest=$(git -C "$clone" rev-parse HEAD)
changed=$(git -C "$clone" diff --name-only --no-renames "$reviewed" "$latest" -- \
    skills/brainstorming \
    skills/systematic-debugging \
    skills/writing-plans \
    skills/requesting-code-review/code-reviewer.md)

if [ -z "$changed" ]; then
    echo "The copied skills are up to date with $latest."
    exit 0
fi
printf 'superpowers changed since %s, now at %s:\n%s\n' "$reviewed" "$latest" "$changed"
echo "Compare: $repository/compare/$reviewed...$latest"
echo "Review these changes, bring over what is worth it, then set reviewed in .github/check-superpowers.sh to $latest."
exit 1
