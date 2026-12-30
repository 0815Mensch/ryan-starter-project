#!/bin/sh
# test-pre-push.sh reads this file: the names not set here are set there.

: "${tmp:?test-pre-push.sh reads this file, so run that one}"
export PRUNES_LEFT_FILE="$tmp/prunes-left"
echo 0 >"$PRUNES_LEFT_FILE"
prune_hook=.git/hooks/reference-transaction
cat >"$prune_hook" <<'MOCK'
#!/bin/sh
state=$1
worktree_folder=$(git rev-parse --path-format=absolute --git-common-dir)/worktrees/tree
prunes_left=$(cat "$PRUNES_LEFT_FILE")
if [ "$state" = prepared ] && [ -d "$worktree_folder" ] && [ "$prunes_left" -gt 0 ]; then
  rm -r "${worktree_folder:?}"
  echo "$((prunes_left - 1))" >"$PRUNES_LEFT_FILE"
fi
MOCK
chmod +x "$prune_hook"

expect_all_prunes_done() {
  prune_case=$1
  [ "$(cat "$PRUNES_LEFT_FILE")" = 0 ] || report_failure "$prune_case: want all prunes done"
  [ "$(git worktree list | wc -l)" -eq 1 ] || report_failure "$prune_case: want no worktree left"
}

for prune_count in 1 4; do
  branch "pruned-$prune_count"
  commit pruned.txt "$prune_count" 'pruned'
  echo "$prune_count" >"$PRUNES_LEFT_FILE"
  expect_run "prunes while git creates the worktree: $prune_count" "pruned-$prune_count"
  says "trying again to check out refs/heads/pruned-$prune_count"
  expect_all_prunes_done "prunes: $prune_count"
done

branch always-pruned
commit pruned.txt always 'always pruned'
echo 5 >"$PRUNES_LEFT_FILE"
push_and_expect_checks 0 refuse 'a worktree pruned at each of the 5 tries' always-pruned
says 'cannot check out refs/heads/always-pruned'
says "update_ref failed for ref 'HEAD'"
expect_all_prunes_done 'pruned at each try'
rm "$prune_hook"
