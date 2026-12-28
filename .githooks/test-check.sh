#!/bin/sh
set -u
unset $(git rev-parse --local-env-vars)
here=$(cd "$(dirname "$0")" && pwd)
tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT
export GIT_CONFIG_GLOBAL="$tmp/gitconfig" GIT_CONFIG_NOSYSTEM=1
git config --global user.name test
git config --global user.email test@localhost
failed=0

mkdir "$tmp/bin" "$tmp/work"
cat > "$tmp/bin/dotnet" <<'MOCK'
#!/bin/sh
echo "$*" >>"$DOTNET_LOG"
case " $* " in
  *' restore '*)
    case "$*" in *'-v q'*) ;; *) echo 'restore noise' ;; esac
    case "$MOCK $*" in
      'missing '*--locked-mode*) echo 'error NU1004: the lock file is out of date'; exit 1 ;;
      'leftover '*--force-evaluate*) echo changed >>tests/packages.lock.json ;;
    esac ;;
  *' msbuild '*)
    case "$*" in *'-v:q'*'-clp:ErrorsOnly'*) ;; *) echo 'build noise' ;; esac
    [ "$MOCK" != build ] || { echo 'A.cs(2,3): error CS0103: missing'; exit 1; } ;;
  *' build '*) echo 'build noise' ;;
  *' test '*)
    echo 'test noise: Test run summary'
    [ "$MOCK" != test ] || { echo 'failed Assert_probe'; echo 'Values differ'; exit 2; } ;;
esac
exit 0
MOCK
printf '#!/bin/sh\n' >"$tmp/bin/uv"
chmod +x "$tmp/bin/dotnet" "$tmp/bin/uv"
export PATH="$tmp/bin:$PATH" DOTNET_LOG="$tmp/dotnet.log"

cd "$tmp/work"
git init -q
mkdir -p .githooks .claude/hooks tests
cp "$here/check" .githooks/
hook_tests='.githooks/test-pre-push.sh .claude/hooks/test-block-merge.sh .githooks/test-check.sh'
for t in $hook_tests; do
  echo '[ "$BROKEN" != "$0" ] || { echo "FAIL mock"; exit 1; }; echo "all pass"' >"$t"
done
echo '{}' >tests/packages.lock.json
git add . && git commit -qm base

run() {
  git checkout -q -- .
  : >"$DOTNET_LOG"
  MOCK=$1 sh .githooks/check >"$tmp/out" 2>&1
  got=$?
}
fail() { echo "FAIL $1"; cat "$tmp/out"; failed=1; }
refuses() { [ "$got" != 0 ] || fail "$1: want a refusal"; }
says() { grep -qF -- "$1" "$tmp/out" || fail "output lacks: $1"; }
ran() { grep -q -- "$1" "$DOTNET_LOG" || fail "dotnet did not get: $1"; }

run green
[ "$got" = 0 ] || fail 'green: want a pass'
[ "$(wc -c <"$tmp/out")" -le 200 ] || fail 'green: more than 200 bytes'
! grep -q noise "$tmp/out" || fail 'green: dotnet output shown'
ran '^msbuild .*-p:Configuration=Release'
ran '^test -c Release --no-build'

run build
refuses 'build error'
[ "$(grep -c 'error CS0103' "$tmp/out")" = 1 ] || fail 'build error: want the error once'
! grep -q '^test ' "$DOTNET_LOG" || fail 'build error: tests ran'

run test
refuses 'failing test'
says 'failed Assert_probe'
says 'Values differ'

run missing
refuses 'package missing'
says NU1004

run leftover
refuses 'package left over'
says tests/packages.lock.json
says 'commit the restored file'

for t in $hook_tests; do
  export BROKEN="$t"
  run green
  refuses "broken $t"
  says 'FAIL mock'
done

[ "$failed" = 0 ] && echo "all pass"
exit "$failed"
