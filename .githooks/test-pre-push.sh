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
git config --global init.defaultBranch main
failed=0
cd "$tmp" || exit 1
hook=.git/hooks/pre-push
older_hook='echo "pre-push: refused, $*" >&2'
lint_hook='echo "pre-push: refused: lint failed" >&2'

commit() {
  printf '%s\n' "$2" > "$1" && git add "$1" && git commit -qm "$3"
}
branch() { git checkout -q -B "$1" "${2:-origin/main}"; }
report_failure() {
  message=$1
  echo "FAIL $message"
  cat "$tmp/out"
  failed=1
}
check() {
  want=$1 name=$2
  shift 2
  if git push -qf origin "$@" >"$tmp/out" 2>&1; then got=pass; else got=refuse; fi
  [ "$got" = "$want" ] || report_failure "$name: want $want, got $got"
}
says() {
  pattern=$1
  grep --quiet "$pattern" "$tmp/out" || report_failure "output lacks: $pattern"
}
push_and_expect_checks() {
  wanted_count=$1 want=$2 name=$3
  shift 3
  : >"$CHECK_LOG"
  check "$want" "$name" "$@"
  got_count=$(wc -l <"$CHECK_LOG")
  [ "$got_count" -eq "$wanted_count" ] || report_failure "$name: want $wanted_count checks, got $got_count"
}
expect_run() {
  name=$1
  shift
  push_and_expect_checks 1 pass "$name" "$@"
}
expect_skip() {
  name=$1
  shift
  push_and_expect_checks 0 pass "$name" "$@"
  says 'not run again'
}
expect_docs_check() {
  want=$1 name=$2
  shift 2
  : >"$DOCS_LOG"
  push_and_expect_checks 0 "$want" "$name" "$@"
  says 'only the docs tests'
  docs_check_count=$(wc -l <"$DOCS_LOG")
  [ "$docs_check_count" -eq 1 ] || report_failure "$name: want 1 docs check, got $docs_check_count"
}
write_document() {
  document=$1 text=$2
  mkdir -p "$(dirname "$document")"
  printf '%s\n' "$text" >"$document"
}
commit_all() {
  message=$1
  git add --all
  git commit --quiet --message "$message"
}
run_check_by_hand() {
  sh .githooks/check >"$tmp/out" 2>&1 || report_failure 'check by hand: want a pass'
}
install_hook() { sh .githooks/install >"$tmp/out" 2>&1; }
install_hook_and_capture_stdout_only() { sh .githooks/install >"$tmp/out"; }
expect_file() {
  file=$1 content=$2 file_case=$3
  [ "$(cat "$file")" = "$content" ] || report_failure "$file_case: want '$content' in $file, got '$(cat "$file")'"
}
expect_our_hook() {
  hook_case=$1
  cmp --silent .githooks/pre-push "$hook" || report_failure "$hook_case: want our hook installed"
}

git init -q --bare origin.git
git clone -q origin.git work 2>/dev/null
cd work || exit 1
commit file.txt base base
git push -q origin main
branch old
commit global.json '{}' project
git checkout -q main
git merge -q old
mkdir .githooks
cp "$here/pre-push" "$here/install" "$here/passed-check.sh" .githooks/
cat >.githooks/check <<'MOCK'
set -e
record=$(sh .githooks/passed-check.sh start)
echo "${CHECK_PUSH_URL-unset}" >>"$CHECK_LOG"
test ! -e broken
sh .githooks/passed-check.sh record "$record"
MOCK
cat >.githooks/check-docs.sh <<'MOCK'
echo >>"$DOCS_LOG"
! grep --quiet broken-doc docs/a.md
MOCK
git add .githooks && git commit -qm hooks
git push -q origin main
export CHECK_LOG="$tmp/checks" DOCS_LOG="$tmp/docs-checks"
printf '%s\n' "$lint_hook" >"$hook"
install_hook_and_capture_stdout_only || report_failure 'another hook: want the install to pass'
says 'pre-push.old and no longer runs'
expect_file "$hook.old" "$lint_hook" 'another hook is kept'
expect_our_hook 'another hook'

printf '%s\n' "$older_hook" >"$hook"
install_hook || report_failure 'older hook of ours: want the install to pass'
expect_file "$hook.old" "$lint_hook" 'an older hook of ours leaves pre-push.old'
expect_our_hook 'older hook of ours'

echo 'second hook' >"$hook"
install_hook && report_failure 'a second other hook: want the install to fail'
says 'Not installed'
expect_file "$hook" 'second hook' 'a second other hook stays'
expect_file "$hook.old" "$lint_hook" 'a second other hook leaves pre-push.old'

rm "$hook" "$hook.old"
install_hook || report_failure 'no hook yet: want the install to pass'
install_hook || report_failure 'our hook again: want the install to pass'
[ ! -e "$hook.old" ] || report_failure 'our hook again: want no pre-push.old'
expect_our_hook 'our hook again'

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
expect_run 'files that passed with an older main' good:refs/heads/newer-main
expect_skip 'passed files to a second ref' good:refs/heads/again
git commit -q --amend -m 'another message'
expect_skip 'the same files with another commit message' good:refs/heads/reworded

branch lagging 'origin/main~1'
commit f.txt f f
expect_run 'a branch behind main' lagging
expect_skip 'a branch behind main, to a second ref' lagging:refs/heads/lagging-again

branch by-hand
commit g.txt g g
run_check_by_hand
expect_skip 'passed by hand' by-hand

branch marker-by-hand
commit n.txt "$(printf '>%.0s' 1 2 3 4 5 6 7) HEAD" marker
run_check_by_hand
check refuse 'conflict marker passed by hand' marker-by-hand
says n.txt

branch changed good
commit a.txt changed changed
expect_run 'other files' changed

git checkout -q main
git commit -q --allow-empty -m 'empty'
git push -q --no-verify origin main
git checkout -qf good
expect_docs_check pass 'main moved without a change to the files' good:refs/heads/after-main

branch twice-bad
commit broken x broken
push_and_expect_checks 1 refuse 'a failing commit' twice-bad
push_and_expect_checks 1 refuse 'the same failing commit again' twice-bad

branch no-record
git rm -q .githooks/passed-check.sh
# The check expands it when it runs.
# shellcheck disable=SC2016
commit .githooks/check 'echo >>"$CHECK_LOG"' 'check without a record'
expect_run 'a commit without passed-check.sh' no-record
! grep --quiet 'passed-check' "$tmp/out" || report_failure 'a commit without passed-check.sh: want no message on it'
expect_run 'a commit without passed-check.sh, to a second ref' no-record:refs/heads/no-record-again

branch docs
documents='docs/a.md docs/ü.md .claude/skills/x/SKILL.md specs/x/spec.md README.md'
for document in $documents 'tools/a docs/b.md'; do
  write_document "$document" old
done
commit_all 'documents'
expect_run 'new documents' docs

for document in $documents; do
  write_document "$document" new
done
commit_all 'new text'
expect_docs_check pass 'only the text of docs changed' docs
expect_docs_check pass 'a docs check is no recorded pass' docs:refs/heads/docs-again

branch docs-broken docs
commit docs/a.md broken-doc 'broken document'
expect_docs_check refuse 'a failing docs test' docs-broken
expect_docs_check refuse 'the same failing docs test again' docs-broken

branch docs-marker docs
commit docs/a.md "$(printf '<%.0s' 1 2 3 4 5 6 7) HEAD" 'marker'
push_and_expect_checks 0 refuse 'a conflict marker in a document' docs-marker
says docs/a.md

branch docs-and-code docs
write_document docs/a.md newer
git add docs/a.md
commit code.txt new 'document and code'
expect_run 'a document and another file changed' docs-and-code

branch docs-added docs
commit docs/added.md new 'added'
expect_run 'a document added' docs-added
branch docs-deleted docs
git rm --quiet docs/a.md
commit_all 'deleted'
expect_run 'a document deleted' docs-deleted
branch docs-renamed docs
git mv docs/a.md docs/renamed.md
commit_all 'renamed'
expect_run 'a document renamed' docs-renamed
branch docs-elsewhere docs
commit 'tools/a docs/b.md' new 'elsewhere'
expect_run 'a markdown file outside the docs folders' docs-elsewhere

branch docs-unsupported docs
git rm --quiet .githooks/check-docs.sh
commit_all 'no docs check'
expect_run 'a commit without check-docs.sh' docs-unsupported
commit docs/a.md newest 'new text'
expect_run 'new text without check-docs.sh' docs-unsupported

git checkout -q main
git merge --quiet docs
git push -q --no-verify origin main
branch docs-main-moved
commit docs/a.md mine 'my text'
git checkout -q main
commit README.md theirs 'their text'
git push -q --no-verify origin main
expect_docs_check pass 'main moved with the text of docs only' docs-main-moved
commit code.txt theirs 'their code'
git push -q --no-verify origin main
expect_run 'main moved with code' docs-main-moved:refs/heads/docs-main-code

# shellcheck source=/dev/null
. "$here/test-pre-push-pruned-worktree.sh"

git checkout -qf good
check refuse 'one bad ref of two' good:refs/heads/g2 bad:refs/heads/b2

expect_url_given() {
  name=$1 wanted_url=$2
  given_url=$(cat "$CHECK_LOG")
  [ "$given_url" = "$wanted_url" ] || report_failure "$name: want the URL '$wanted_url', got '$given_url'"
}
branch url-of-a-branch
commit u.txt u u
expect_run 'a branch' url-of-a-branch
expect_url_given 'a branch' "$(git remote get-url --push origin)"
branch url-of-a-tag
commit v.txt v v
git tag tagged
expect_run 'a tag' tagged
expect_url_given 'a tag' ''
branch url-of-main
commit w.txt w w
expect_run 'a push to main' url-of-main:main
expect_url_given 'a push to main' ''

branch offline
commit e.txt e e
git remote set-url origin "$tmp/nowhere"
git remote set-url --push origin "$tmp/origin.git"
check refuse 'origin/main cannot be fetched' offline

git init -q --bare "$tmp/empty.git"
git remote set-url origin "$tmp/empty.git"
git remote set-url --push origin "$tmp/empty.git"
branch first good
commit first.txt first first
git update-ref -d refs/remotes/origin/main
expect_run 'first push to an empty remote' first:main
git -C "$tmp/empty.git" update-ref -d refs/heads/main
git update-ref -d refs/remotes/origin/main
expect_skip 'passed files to an empty remote again' first:refs/heads/second
git push -q --delete origin main 2>/dev/null
git -C "$tmp/empty.git" update-ref -d refs/heads/main
branch first-bad good
commit broken x broken
check refuse 'failing first push' first-bad:main

[ "$(git worktree list | wc -l)" = 1 ] || { echo 'FAIL: worktrees left'; failed=1; }
[ "$failed" = 0 ] && echo "all pass"
exit "$failed"
