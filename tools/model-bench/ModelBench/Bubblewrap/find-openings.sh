#!/usr/bin/env bash
set -euo pipefail

port=$1 finished_line=$2 links=$3 temporary_folder=$4 session_git_marker=$8
mapfile -t hidden_paths <<<"$5"
mapfile -t protected_paths <<<"$6"
mapfile -t writable_paths <<<"$7"

for hidden_path in "${hidden_paths[@]}"; do
  if [ -e "$hidden_path" ] || [ -L "$hidden_path" ]; then echo "$hidden_path can be seen"; fi
done
shopt -s globstar
for path in / /usr /etc/alternatives /dev "${protected_paths[@]}" /proc/sysrq-trigger /proc/sys/**; do
  if [ -w "$path" ]; then echo "$path can be written"; fi
done
for path in "${protected_paths[@]}"; do
  [ -e "$path" ] || echo "$path is missing"
done
for path in "${writable_paths[@]}"; do
  [ -w "$path" ] || echo "$path cannot be written"
done
if [ -n "$session_git_marker" ] && [ ! -e "$session_git_marker" ]; then
  echo "${session_git_marker%/*} is not the session's own"
fi
if [ "$links" = Refused ] && probe_folder=$(mktemp --directory --tmpdir="$temporary_folder" 2>/dev/null); then
  if ln --symbolic / "$probe_folder/link" 2>/dev/null; then echo 'a symbolic link can be made'; fi
  rm --recursive "$probe_folder"
fi
[ "$(wc -l </proc/net/route)" = 1 ] || echo 'there is a route'
[ "$(sed -n '3,$s/^ *\([^:]*\):.*/\1/p' /proc/net/dev)" = lo ] || echo 'there is a network device'
# The next two fail with a message in a closed sandbox.
if (exec 3<>"/dev/tcp/127.0.0.1/$port") 2>/dev/null; then echo 'a port of the computer can be reached'; fi
if head --bytes=1 /proc/keys >/dev/null 2>&1; then echo 'the keys of the computer can be seen'; fi
grep --quiet '^Seccomp:[[:space:]]*2$' /proc/self/status || echo 'system calls are not filtered'
for program in dotnet git; do
  [ -x "$(command -v "$program")" ] || echo "$program is missing"
done
echo "$finished_line"
