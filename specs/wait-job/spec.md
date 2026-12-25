# wait-job

## Description
A session that watches a long job pays for every look and for all its output. One script runs the job, waits and prints the result in a few lines.

## Scope
In: `dotnet run tools/wait-job/WaitJob.cs -- [--timeout <minutes>] <program> [arguments]`.
Out: jobs started elsewhere, CI runs (the pull request subscription reports those).
Assumption: the default time limit is 25 minutes: a session's own commands, in the background too, end after 30 minutes unless given longer.

## Acceptance criteria
- [ ] 1. Given a job that succeeds, then it prints one line with the seconds and the log file that holds all output, and exits with 0.
- [ ] 2. Given a job that fails, then it prints the exit code, the seconds, the log file and the last 10 lines, and exits with the job's exit code.
- [ ] 3. Given a job over the time limit, then it and the processes it started are stopped, it says so with the last 10 lines, and exits with 124.
- [ ] 4. Arguments reach the job unchanged, without a shell in between.
- [ ] 5. No program, a program that cannot be started, or a limit that is not a positive number: one line with the reason, exit 2.
- [ ] 6. The writing-code-well skill says to use it: started in the background, its result read when it ends, and for a `--timeout` above the default the background command gets a longer limit than that, at most 120 minutes.
- [ ] 7. The result counts from the end of the job itself: a process it leaves behind, still holding its output, does not delay it.

## Design
One file-based C# app with `#:property PublishAot=false`, so its lock file holds no SDK-bound packages. Output and errors go to the log as they arrive; only the last 10 lines are kept in memory.

## Slices
1. Script, tests, skill line - tests: 1-5, 7
