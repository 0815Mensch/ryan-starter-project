# Clean shell

The strict standards for shell scripts: `.sh` files and hooks without an extension. They are the rules of
[clean-csharp.md](clean-csharp.md) as far as shell allows. Someone who knows little shell must be able to follow
the script.

- The check runs shellcheck ([check-shell.sh](../../../.githooks/check-shell.sh)), which finds only some breaks: check
  your own diff against each rule before a review; a reviewer reports a break as Important.
- Old code you touch follows them too.
- Where [SKILL.md](SKILL.md) differs, such as in how names are written, this file wins for shell.
- Where shell may be used at all: writing-code-well, "While writing".

## Setup

### 1. The first line names the shell the script is written for
`#!/bin/sh` with only POSIX shell is the default. `#!/usr/bin/env bash` where it needs what only bash has, such as
arrays or `[[ ]]`.
```sh
#!/bin/sh
if [[ $answer == yes ]]; then                                          # bad: sh has no [[ ]]

if [ "$answer" = yes ]; then                                           # good
```

### 2. A script stops at the first failure
`set -eu`, in bash `set -euo pipefail`. A script that goes on after a failure on purpose, such as a test runner,
uses `set -u` and checks each result.

- `set -e` does nothing inside a function called by `if`, `&&` or `||`: check there by hand.
- `sh` has no `pipefail`, so a failure left of a pipe goes unseen: write to a file or a variable first.
- Where a failing status is a normal answer, ask for it, and end a function with `if`, not with `[ ... ] && command`.
```sh
#!/bin/sh
cd "$folder"                                                           # bad: a failed cd deletes in the wrong place
rm -rf build

#!/bin/sh
set -eu                                                                # good
cd "$folder"
rm -rf build
```
```sh
matches=$(grep 'TODO' "$document")                                     # bad: no match ends the script

status=0                                                               # good: 0 found, 1 not found
matches=$(grep 'TODO' "$document") || status=$?
[ "$status" -le 1 ] || die "cannot read $document"
```

## Names

### 3. A name tells what you get, without reading the function
It names the job. No `check`, `handle`, `process` or `run` alone, no `data` or `value`. A function starts with a verb
that says what it does, also that it changes, creates or deletes something.
```sh
base() { ... }                                                         # bad
fetch_main_branch() { ... }                                            # good
```

### 4. `snake_case`, and capitals only for the environment
Functions and variables are `snake_case`. `UPPER_CASE` only for environment variables.
```sh
CheckLog=$1; HERE=$(pwd)                                               # bad
check_log=$1; script_folder=$(pwd)                                     # good
export DOTNET_NOLOGO=1
```

### 5. A flag reads as a yes or no question, never as a negative
```sh
fetched=1;  not_ready=                                                 # bad
is_fetched=yes;  is_ready=no                                           # good
```

### 6. No abbreviations
Free: `i`, `tmp`, `id` and the names of commands.
```sh
for f in *.md; do n=$((n + 1)); done                                   # bad
for document in *.md; do document_count=$((document_count + 1)); done  # good
```

### 7. A number says its unit
```sh
timeout=300                                                            # bad
timeout_seconds=300                                                    # good
```

## Size and order

### 8. Small functions, files and lines
A function has at most 30 lines between its braces, a script 300 lines of code (empty and comment lines do not
count), a line 120 characters. At most 3 `if`, loops or `case` inside each other. Split by meaning. A script that
outgrows this is work for C#.

### 9. A list that does not fit on one line has one item per line
```sh
# bad
git diff --name-only "$reviewed" "$latest" -- skills/debugging \
    skills/writing-plans

# good
git diff --name-only "$reviewed" "$latest" -- \
    skills/debugging \
    skills/writing-plans
```

### 10. A file reads from top to bottom
Settings first, then functions, then the steps of the script. A shell function must stand above its first call, so
here a helper stands above the function that uses it.

## One thing at a time

### 11. A question does not change anything on the side
A condition may ask whether an action worked, such as `if ! git merge ...`. It does not hide a change inside a
question about something else.
```sh
if [ -z "$(git stash pop)$(git status --porcelain)" ]; then            # bad: the question restores files

git stash pop                                                          # good
if [ -z "$(git status --porcelain)" ]; then
```

### 12. `&&` with `||` is not an `if`
`a && b || c` also runs `c` when `b` fails.
```sh
[ -f "$log" ] && print_errors "$log" || echo 'no log'                  # bad

if [ -f "$log" ]; then                                                 # good
    print_errors "$log"
else
    echo 'no log'
fi
```

### 13. A long condition gets a name
More than 3 `&&` or `||` go into a function that says what they ask.
```sh
if is_in_the_hall "$seat" && is_free "$seat"; then                     # good
```

### 14. A pipe computes text, a loop does something
`while read` behind a pipe runs in a subshell: its variables are gone after it. Feed it with a redirection. A command
in the loop that reads input eats the lines: give it `</dev/null`.
```sh
list_drafts | xargs rm                                                 # bad: what about a name with a space?

list_drafts >"$tmp/drafts"                                             # good
while IFS= read -r draft; do
    rm -- "$draft"
done <"$tmp/drafts"
```

## Values

### 15. A function answers in one way
It prints one value, or its exit status says yes or no. Messages go to stderr. A value is printed with `printf`: the
`echo` of `sh` changes backslashes.
```sh
find_folder() { echo 'searching'; echo "$folder"; }                    # bad: the caller gets both

find_folder() { echo 'searching' >&2; printf '%s\n' "$folder"; }       # good
```

### 16. Arguments get names at the top, once
`$1` and friends appear only in the first lines of a script or function.

- In bash every variable of a function is `local`; declare it and assign it from `$( )` in two lines, or the exit status is lost.
- In `sh` every variable is global: give each its own name, or write a function that only prints with `( )` for its body.

```sh
copy_menu() { cp "$1/$3" "$2/$3"; }                                    # bad: what is $3?

copy_menu() {                                                          # good
    source_folder=$1 target_folder=$2 menu=$3
    cp "$source_folder/$menu" "$target_folder/$menu"
}
```

### 17. Every expansion is quoted
`"$name"`, `"$(command)"`, `"$@"`. Free: a plain assignment (`log=$1`), the word after `case`, and a list split on
purpose, with the reason in a comment. A path to delete is never empty: `set -u` lets an empty variable through.
```sh
rm -rf $folder/$name                                                   # bad: a space splits it
rm -rf "$folder/$name"                                                 # bad: both empty is `rm -rf /`

rm -rf "${folder:?}/${name:?}"                                         # good
```

### 18. Text from outside is checked once, where it comes in
Arguments, input, file content and names of files and branches. Check them at the top, never run them as code (`eval`,
`sh -c "$text"`). Put `--` before a file name from outside. Git reads what follows `--` as a file, so check a branch
name with `git check-ref-format --branch "$branch" >/dev/null` instead.
```sh
sh -c "rm $draft"                                                      # bad: the name can be a command

rm -- "$draft"                                                         # good
```

### 19. One state is one variable, not several flags
```sh
is_running=yes; has_failed=; is_closed=                                # bad
printer_state=running                                                  # good: waiting, running, failed or closed
```

### 20. A flag of a command that a reader cannot guess is written long
```sh
git merge -q --no-edit "$base"                                         # bad
git merge --quiet --no-edit "$base"                                    # good
```

## Errors

### 21. A failure is never silenced without its reason
`|| true` and `2>/dev/null` hide every error, not only the expected one.
```sh
git worktree remove --force "$tree" 2>/dev/null || true                # bad

# The tree is missing when the check never started.
git worktree remove --force "$tree" 2>/dev/null || true                # good
```

### 22. Ask the command itself
```sh
command -v dotnet; if [ $? -ne 0 ]; then                               # bad

if ! command -v dotnet >/dev/null; then                                # good
```

### 23. A refusal says why, on stderr, with a failing exit status
Where the caller defines the status, use that one: a Claude Code hook refuses with `exit 2`, and `exit 1` lets the
call through. A guard hook also turns an unexpected failure into `exit 2`.
```sh
[ -d "$tree" ] || exit                                                 # bad: nothing said

die() { echo "install.sh: $*" >&2; exit 1; }                           # good
[ -d "$tree" ] || die "no folder $tree"
```

### 24. Temporary files come from `mktemp` and go with a `trap`
```sh
log=/tmp/check.log                                                     # bad: two runs share it

log=$(mktemp)                                                          # good
trap 'rm -f "$log"' EXIT
trap 'exit 1' INT TERM                                                 # sh skips the EXIT trap on these without it
```

## Nothing double, nothing left over

### 25. The same lines a second time get one home
A function, or a loop over what differs.

### 26. No leftovers
No unused variable or function, no commented-out code, no `TODO`, no `set -x`.

### 27. A comment stands on or directly above the line it explains and never names a ticket or pull request
If one may stay at all, see "Comments" in [SKILL.md](SKILL.md).

## Tests

### 28. A test reads like a story
Each case is one call with a sentence that says what is checked. A failure prints the case, what was expected and
what came. Test data says what it stands for.
```sh
t 1 a b                                                                # bad
expect_push refuse 'a commit with a failing test' broken-test          # good
```
