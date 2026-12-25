# Plan for the four token scripts (SFGR-255)

Four branches from origin/main, one PR each, none stacked: claude/sfgr-255-<name>.
Each branch: commit 1 `specs/<name>/spec.md` + `specs/<name>/work/plan.md`, commit 2 tests and script
(tests written and seen failing first), commit 3 finalize. Check: `sh .githooks/check`.
Commit and PR titles start with "SFGR-255".

## Common to all four
- `tools/<name>/<Name>.cs`: .NET file-based app, first line `#:property PublishAot=false`, one class named
  like the file with an explicit `Main` returning the exit code, in a namespace; its `packages.lock.json` is
  committed, and `#:property RestoreLockedMode=true` makes a stale one fail the script's tests (NU1004).
  Each script has its own small process runner (stdout and stderr read together): a shared project would
  tie the four independent PRs together.
- `tests/Starter.Tests/ProgramRun.cs` (byte-identical in all four): record of exit code, output, errors;
  starts a program in a folder with extra environment values; runs a script with `dotnet run <path> --`.
- `tests/Starter.Tests/RepoRoot.cs` (byte-identical in all four): the FindRepoRoot now private in
  WikiTests.cs, which then calls it (same change in all four).
- `tests/Starter.Tests/<Name>Tests.cs`; no csproj or slnx change. Test names start with `Assert_`.
- `docs/wiki/specs.md`: one row, pr-status after Greeting, check-open-prs after Build rules, local-run
  after Docs wiki, wait-job after Pre-push hook. All four are combined locally to prove there is no conflict.
- One line in a skill or CLAUDE.md, as the spec's criterion says.
- Stand-in `gh` (pr-status, check-open-prs): `tests/Starter.Tests/StandInGh.cs`, byte-identical in both:
  writes a shell script named `gh` into a temporary folder that prints the file prepared for the API path
  given, fails with a message when there is none; its folder goes first on PATH. Tests skip on Windows.

## pr-status
Script: repository from `git remote get-url origin` (last two parts when split at `/` and `:`, without .git). `gh api`:
`pulls?state=open`, `pulls/<n>` (mergeable true, false, null), `commits/<sha>/check-runs`,
`commits/<sha>/status`, `issues/<n>/comments`; every list with `per_page=100&page=N` until a short page.
Checks: failed (failure, cancelled, timed_out, action_required, startup_failure, stale; status failure,
error) before running (not completed; status pending) before passed (rest); none when both lists are empty.
Title: drop control, format and line separator characters, cut at 80.
Line: `#<n> [draft ]mergeable:<m> checks:<c> review:<r> proof:<p> <title>`.
Tests (criteria): two PRs with every column (1); a short page ends and a full page is followed (1);
running, failed, none, passed checks (1); combined comment, table headers Criterion / # / number, proof
table with `| Check |`, old commit (2); outsider comment ignored (3); escape and long title (4); no open PR,
failing gh (5). Skill line in reviewing-work "Before calling a PR ready" (6).

## check-open-prs
Script: `git fetch origin +refs/heads/main:refs/remotes/origin/main`; list from `gh api` paged; drafts left
out; fork = head.repo null or its full_name differs from base.repo.full_name (ignoring case). Else
`git fetch origin refs/pull/<n>/head`, `git rev-parse FETCH_HEAD`, `git worktree add --detach` in a folder
from `Directory.CreateTempSubdirectory`, `git merge --no-ff --no-commit origin/main` there (with a throwaway
`user.name` and `user.email` through `-c`, so nothing is committed or signed), conflicts from `git diff --name-only --diff-filter=U`, then
`sh .githooks/check`; all output to `<n>.log` in the temporary folder; `git worktree remove --force` in a
finally. The folder is deleted unless a log is named in the output. Lines: per problem, then
`Checked <k> pull requests against main <sha7>: all pass.` or `...: <f> failed.`
Exit 1 on any conflict, failure or fetch error.
Tests: a bare origin with main, a `refs/pull/<n>/head` per case and a small `.githooks/check`; passing (1),
conflict (2), failing check with 20 lines and a second PR still checked (3), fork and deleted repo (4),
branches, HEAD, `git status`, `git worktree list` unchanged with an uncommitted file (5), unfetchable PR,
unreachable origin, failing gh (6), draft (8). Skill line in coordinating-subagents,
"Pull requests and branches" (7), one short line.

## local-run
Script: root from `git rev-parse --show-toplevel`; jobs are `*.txt` in the folder, ordinal order; the old
`<job>.answer` is removed first. `@<path>`: the full path under the root must be in
`git ls-files -z --cached --others --exclude-standard` and no part of it below the root may be a link.
Then the length check, then POST `/api/generate` (model, prompt, stream false, think false, num_ctx 32768,
temperature 0.2), 10 minutes. A connection error ends the run; an error status or time-out fails that job.
At the end, when Ollama was reached, POST `/api/generate` with `keep_alive: 0`; a failure there is one line.
Tests with a stand-in Ollama (HttpListener on 127.0.0.1, free port, given by OLLAMA_URL): answers and report,
request settings, --model and LOCAL_CODER_MODEL (1); file put in, ignored, outside, linked file (2); too
long after the file is put in (3); error status, old answer removed, next job runs (4); nothing listening,
missing folder, no jobs (5); unload request last (6). Line in CLAUDE.md "Local model" (7).

## wait-job
Script: `--timeout` optional first, default 25, a finite positive number that fits a wait. `Process` with
`ArgumentList`, stdin closed, stdout and stderr each read line by line into `job.log` in a temporary folder
(flushed per line), the last 10 lines kept. `WaitForExit(limit)`; then at most half a second for the
readers, so a left-behind child does not delay. Over the limit: `Kill(entireProcessTree: true)`, exit 124.
Tests (sh, skipped on Windows): success line and log (1); exit code 3 with 12 lines, last 10 shown (2);
time-out with `--timeout 0.02`, child process gone afterwards (3); arguments with spaces, quotes and `$`
(4); no program, unknown program, limit 0, -1, "x" (5); background `sleep 20` left behind, result at once
(7). Skill line in writing-code-well "While writing" (6).
