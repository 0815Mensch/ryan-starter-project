#!/usr/bin/env bash
set -euo pipefail

port=$1 copy=$2 packages=$3 finished_line=$4
shift 4

for hidden_path; do
  if [ -e "$hidden_path" ] || [ -L "$hidden_path" ]; then echo "$hidden_path can be seen"; fi
done
shopt -s globstar
for path in / /usr /etc/alternatives "$packages" /dev "$copy/.git" /proc/sysrq-trigger /proc/sys/**; do
  if [ -w "$path" ]; then echo "$path can be written"; fi
done
[ -w "$copy" ] || echo "$copy cannot be written"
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
