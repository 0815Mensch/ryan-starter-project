#!/bin/sh
set -eu

die() {
  echo "passed-check: $*" >&2
  exit 1
}

name_record() {
  merged_main=$1
  tree=$(git rev-parse 'HEAD^{tree}')
  printf '%s-%s\n' "$tree" "${merged_main:-none}"
}

has_only_committed_files() {
  changes=$(git status --porcelain --untracked-files=normal --ignore-submodules=none) || return 1
  [ -z "$changes" ] || return 1
  marked_files=$(git ls-files -v) || return 1
  ! printf '%s\n' "$marked_files" | grep --quiet '^[^H]'
}

print_countable_record() {
  has_only_committed_files || return 0
  if checked_main=$(git rev-parse --verify --quiet refs/remotes/origin/main); then
    git merge-base --is-ancestor "$checked_main" HEAD || return 0
  fi
  name_record "$checked_main"
}

action=${1-}
started_record=${2-}
wanted_main=${2-}
records_folder=$(git rev-parse --git-common-dir)/passed-checks
case $action in
  start)
    record=$(print_countable_record)
    if [ -n "$record" ]; then
      rm -f -- "${records_folder:?}/$record"
    fi
    printf '%s\n' "$record"
    ;;
  record)
    if [ -n "$started_record" ] && [ "$(print_countable_record)" = "$started_record" ]; then
      mkdir -p "$records_folder"
      : >"$records_folder/$started_record"
    fi
    ;;
  find)
    record=$(name_record "$wanted_main")
    [ -f "$records_folder/$record" ]
    ;;
  *) die "unknown action '$action'" ;;
esac
