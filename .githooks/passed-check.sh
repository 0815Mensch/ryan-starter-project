#!/bin/sh
set -eu

document_line='(100[0-7]+ blob) [0-9a-f]+([[:space:]]((\.claude/skills|docs|specs)/.*|[^/]*)\.md)'

die() {
  echo "passed-check: $*" >&2
  exit 1
}

name_record() {
  merged_main=$1
  tree=$(git rev-parse 'HEAD^{tree}')
  printf '%s-%s\n' "$tree" "${merged_main:-none}"
}

name_code_record() {
  files=$(git -c core.quotePath=false ls-tree -r HEAD)
  files_without_document_text=$(printf '%s\n' "$files" | sed -E "s#^$document_line\$#\1\2#")
  code_id=$(printf '%s\n' "$files_without_document_text" | git hash-object --stdin)
  printf 'code-%s\n' "$code_id"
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
      code_record=$(name_code_record)
      rm -f -- "${records_folder:?}/$record" "${records_folder:?}/$code_record"
    fi
    printf '%s\n' "$record"
    ;;
  record)
    if [ -n "$started_record" ] && [ "$(print_countable_record)" = "$started_record" ]; then
      code_record=$(name_code_record)
      mkdir -p "$records_folder"
      : >"$records_folder/$started_record"
      : >"$records_folder/$code_record"
    fi
    ;;
  find)
    record=$(name_record "$wanted_main")
    [ -f "$records_folder/$record" ]
    ;;
  find-code)
    code_record=$(name_code_record)
    [ -f "$records_folder/$code_record" ]
    ;;
  *) die "unknown action '$action'" ;;
esac
