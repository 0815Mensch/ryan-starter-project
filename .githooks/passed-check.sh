#!/bin/sh
set -eu

die() {
  echo "passed-check: $*" >&2
  exit 1
}

name_record() {
  main_commit=$1
  tree=$(git rev-parse 'HEAD^{tree}')
  printf '%s-%s\n' "$tree" "${main_commit:-none}"
}

has_only_committed_files() {
  changes=$(git status --porcelain --untracked-files=normal --ignore-submodules=none) || return 1
  [ -z "$changes" ] || return 1
  marked_files=$(git ls-files -v) || return 1
  # Any tag but H, such as of skip-worktree or assume-unchanged, is a file git may not compare.
  ! printf '%s\n' "$marked_files" | grep --quiet '^[^H]'
}

print_countable_record() {
  has_only_committed_files || return 0
  if checked_main=$(git rev-parse --verify --quiet refs/remotes/origin/main); then
    git merge-base --is-ancestor "$checked_main" HEAD || return 0
  fi
  name_record "$checked_main"
}

action=${1-} argument=${2-}
records=$(git rev-parse --git-common-dir)/passed-checks
case $action in
  start)
    record=$(print_countable_record)
    if [ -n "$record" ]; then
      rm -f -- "${records:?}/$record"
    fi
    printf '%s\n' "$record"
    ;;
  record)
    if [ -n "$argument" ] && [ "$(print_countable_record)" = "$argument" ]; then
      mkdir -p "$records"
      : >"$records/$argument"
    fi
    ;;
  find)
    record=$(name_record "$argument")
    [ -f "$records/$record" ]
    ;;
  *) die "unknown action '$action'" ;;
esac
