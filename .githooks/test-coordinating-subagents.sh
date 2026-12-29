#!/bin/sh
set -eu
cd "$(dirname "$0")/.."
dir=.claude/skills/coordinating-subagents
skill=$dir/SKILL.md
fail=0
expect_line() { # file, text: the text must be a whole line of the file
  grep -qxF -- "$2" "$1" || { echo "missing in $1: $2" >&2; fail=1; }
}
expect_text() { # file, text: the text must appear in the file
  grep -qF -- "$2" "$1" || { echo "missing in $1: $2" >&2; fail=1; }
}
for file in daily-check.md worker-environments.md; do
  [ -f "$dir/$file" ] || { echo "no $dir/$file" >&2; fail=1; }
done
expect_line "$skill" '### Comments on open pull requests'
expect_line "$skill" '## Worker environments'
expect_text "$skill" '](daily-check.md)'
expect_text "$skill" '](worker-environments.md)'
while IFS= read -r line; do
  expect_line "$dir/daily-check.md" "$line"
done <<'WORDS'
- The daily check: once a day, the coordinating session lists the open pull requests with `(cd tools/pr-status && dotnet run PrStatus.cs)` (it prints no comments; pull request numbers after `--` list only those, and a number that is no open pull request, or an argument that is no number, exits with 1), then reads the comments of each with `gh api --paginate`: `repos/<owner>/<repo>/pulls/<n>/comments` (comments on the diff), `repos/<owner>/<repo>/issues/<n>/comments` (the conversation) and `repos/<owner>/<repo>/pulls/<n>/reviews` (the review summaries). It also reads them when the user says they commented on one. The sessions' review table and Proof of testing comments are not feedback.
- Only comments by the owner, a member or a collaborator of the repository count; the coordinating session tells the user about any other comment and starts no session for it. A comment already answered in its thread, or already given to a session whose last line is not yet READY, is left to that session.
- A comment that needs a change goes to a small fresh session, not to the session whose last line was READY. A PR with a session still working on it goes to that session, not to a new one. The fresh session's start names the PR's branch as `source_revision` and `outcome_branch`, and the repo as `source_url`; its prompt uses the Prompt template, with the PR and the comment's link as the goal, the change asked for, and `Done when` as "each thread answered as handling-pr-feedback says; the full check passes at its push (writing-code-well, \"The full check\")". Its model and effort come from "Model and effort".
- Its one commit per thread and its reply in the thread follow handling-pr-feedback.
- A question-only comment goes to a small fresh session too, started with the same repo and branch as above (or to the session still working on the PR), which answers it in the thread with no commit (handling-pr-feedback). A comment that needs no reply at all is left as it is.
WORDS
while IFS= read -r line; do
  expect_line "$dir/worker-environments.md" "$line"
done <<'WORDS'
- A cloud environment can block tools that a kind of work does not need (setup: [docs/wiki/setup.md](../../../docs/wiki/setup.md), "Worker environment"). Blocking is per kind of work, not all or nothing: several environments are fine, one for each set of tools.
- Start a worker in the environment that blocks the tools its work does not use. Work that uses a tool stays in an environment that has it.
- When a kind of work could drop another set of tools, the coordinating session tells the user which tools and proposes an environment for it. The user approves it; nothing is created or changed without that approval.
- The tools blocked in a worker environment are for workers only; the coordinating session keeps all of its tools. A worker in such an environment cannot schedule checks, so it follows its PR through its subscription and never asks for a `send_later` check.
WORDS
[ -f docs/wiki/setup.md ] || { echo 'docs/wiki/setup.md does not resolve' >&2; fail=1; }
[ "$fail" = 0 ] || exit 1
echo 'coordinating-subagents: moved sections and links pass'
