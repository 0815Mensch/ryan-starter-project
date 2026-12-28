#!/bin/sh
# Runs the pinned shellcheck over every shell script of the repository. Run it from the root.
set -eu

release=v0.11.0
release_url=https://github.com/koalaman/shellcheck/releases/download/$release
cache_folder=${XDG_CACHE_HOME:-$HOME/.cache}/shellcheck-$release
shebang_pattern='^#! *([^ ]*/|[^ ]*/env +)(ba|da)?sh([[:space:]]|$)'

die() {
  echo "check-shell: $*" >&2
  exit 1
}

choose_archive() {
  system=$(uname -s)-$(uname -m)
  case $system in
    Linux-x86_64)
      archive=shellcheck-$release.linux.x86_64.tar.xz
      archive_checksum=8c3be12b05d5c177a04c29e3c78ce89ac86f1595681cab149b65b97c4e227198
      program=shellcheck
      ;;
    MINGW*-x86_64 | MSYS*-x86_64)
      archive=shellcheck-$release.zip
      archive_checksum=8a4e35ab0b331c85d73567b12f2a444df187f483e5079ceffa6bda1faa2e740e
      program=shellcheck.exe
      ;;
    *) die "no pinned shellcheck for $system" ;;
  esac
}

unpack_program() {
  download_folder=$1
  case $archive in
    *.zip) unzip -q "$download_folder/$archive" "$program" -d "$download_folder" ;;
    *)
      tar --extract --xz --file "$download_folder/$archive" --directory "$download_folder" &&
        mv "$download_folder/shellcheck-$release/$program" "$download_folder/$program"
      ;;
  esac
}

download_shellcheck() (
  mkdir -p "$cache_folder"
  download_folder=$(mktemp -d "$cache_folder/download.XXXXXX")
  trap 'rm -rf "$download_folder"' EXIT
  trap 'exit 1' INT TERM
  url=$release_url/$archive
  curl --fail --silent --show-error --location --retry 3 --output "$download_folder/$archive" "$url" ||
    die "cannot download $url"
  echo "$archive_checksum  $download_folder/$archive" | sha256sum --check --status || die "wrong checksum of $url"
  unpack_program "$download_folder" || die "cannot unpack $url"
  # A check running side by side may have put it there first.
  mv "$download_folder/$program" "$cache_folder/$program" || [ -x "$cache_folder/$program" ]
)

list_shell_scripts() {
  git -c core.quotePath=false ls-files --cached --others --exclude-standard -- '*.sh'
  # This file is a match, so a failing git grep is always an error.
  git -c core.quotePath=false grep --untracked -I --line-number --extended-regexp "$shebang_pattern" >"$tmp/shebangs"
  sed -n 's/:1:#!.*//p' "$tmp/shebangs"
}

copy_without_carriage_returns() {
  copy_folder=$1
  shift
  for script; do
    mkdir -p "$copy_folder/$(dirname -- "$script")"
    tr -d '\r' <"$script" >"$copy_folder/$script"
  done
}

choose_archive
if [ ! -x "$cache_folder/$program" ]; then
  download_shellcheck
fi
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
trap 'exit 1' INT TERM
list_shell_scripts >"$tmp/scripts"
sort -u "$tmp/scripts" >"$tmp/sorted_scripts"
set --
while IFS= read -r script; do
  # A deleted script stays listed until the deletion is staged.
  if [ -f "$script" ]; then
    set -- "$@" "$script"
  fi
done <"$tmp/sorted_scripts"
# With core.autocrlf the checkout adds carriage returns that the commit does not have.
if [ "$(git config core.autocrlf)" = true ]; then
  copy_without_carriage_returns "$tmp/copy" "$@"
  cd "$tmp/copy"
fi
SHELLCHECK_OPTS='' "$cache_folder/$program" --norc --format=gcc -- "$@"
