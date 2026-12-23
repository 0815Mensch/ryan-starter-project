#!/bin/sh
set -u
unset $(git rev-parse --local-env-vars)
here=$(cd "$(dirname "$0")" && pwd)
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
export GIT_CONFIG_GLOBAL="$tmp/gitconfig" GIT_CONFIG_NOSYSTEM=1
git config --global user.name test
git config --global user.email test@localhost
git config --global init.defaultBranch main
failed=0
cd "$tmp"

commit() {
  printf '%s\n' "$2" > "$1" && git add "$1" && git commit -qm "$3"
}
branch() { git checkout -q -B "$1" "${2:-origin/main}"; }
check() {
  want=$1 name=$2
  shift 2
  if git push -qf origin "$@" >"$tmp/out" 2>&1; then got=pass; else got=refuse; fi
  [ "$got" = "$want" ] || { echo "FAIL $name: want $want, got $got"; cat "$tmp/out"; failed=1; }
}
says() { grep -q "$1" "$tmp/out" || { echo "FAIL output lacks: $1"; cat "$tmp/out"; failed=1; }; }

git init -q --bare origin.git
git clone -q origin.git work 2>/dev/null
cd work
commit file.txt base base
git push -q origin main
branch old
commit global.json '{}' project
git checkout -q main
git merge -q old
mkdir .githooks
cp "$here/pre-push" "$here/install" .githooks/
commit .githooks/check 'echo >>"$CHECK_LOG"; test ! -e broken' hooks
git add .githooks && git commit -qm hooks
git push -q origin main
export CHECK_LOG="$tmp/checks"
sh .githooks/install

branch good
commit a.txt a good
check pass 'good commit' good

branch bad
commit broken x broken
check refuse 'failing check' bad

branch old-bad old
commit broken x broken
check refuse 'branch without the hook, broken' old-bad
branch old-good old
commit b.txt b good
check pass 'branch without the hook, good' old-good

branch marker
commit m.txt "$(printf '<%.0s' 1 2 3 4 5 6 7) HEAD" marker
check refuse 'conflict marker' marker
says m.txt
branch heading
commit h.md "$(printf 'Title\n=======')" heading
check pass 'setext heading' heading

branch clash
commit same.txt mine mine
git checkout -q main
commit same.txt theirs theirs
git push -q --no-verify origin main
git checkout -q clash
check refuse 'conflict with main' clash
says same.txt

branch behind 'origin/main~1'
commit c.txt c c
git checkout -q main
commit broken x 'break main'
git push -q --no-verify origin main
git update-ref refs/remotes/origin/main HEAD~1
git checkout -q behind
check refuse 'broken only after merging the fetched main' behind
git checkout -q main
git rm -q broken && git commit -qm fix && git push -q --no-verify origin main

branch dirty
commit d.txt d d
touch broken
check pass 'uncommitted files are not tested' dirty
[ -e broken ] && [ "$(git branch --show-current)" = dirty ] || { echo 'FAIL checkout changed'; failed=1; }
rm broken

: >"$CHECK_LOG"
check pass 'delete a branch' :dirty
git checkout -q --orphan pictures
git rm -rqf .
commit p.png p pictures
check pass 'no global.json' pictures
[ -s "$CHECK_LOG" ] && { echo 'FAIL: built for nothing'; failed=1; }

git checkout -qf good
check refuse 'one bad ref of two' good:refs/heads/g2 bad:refs/heads/b2

branch offline
commit e.txt e e
git remote set-url origin "$tmp/nowhere"
git remote set-url --push origin "$tmp/origin.git"
check refuse 'origin/main cannot be fetched' offline

git init -q --bare "$tmp/empty.git"
git remote set-url origin "$tmp/empty.git"
git remote set-url --push origin "$tmp/empty.git"
git checkout -qf good
check pass 'first push to an empty remote' good:main
git push -q --delete origin main 2>/dev/null
git -C "$tmp/empty.git" update-ref -d refs/heads/main
branch first-bad good
commit broken x broken
check refuse 'failing first push' first-bad:main

[ "$(git worktree list | wc -l)" = 1 ] || { echo 'FAIL: worktrees left'; failed=1; }
[ "$failed" = 0 ] && echo "all pass"
exit "$failed"
