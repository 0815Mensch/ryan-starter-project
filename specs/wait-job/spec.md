# wait-job

## Description
A session that watches a long job pays for every look and for all its output. `dotnet run tools/wait-job/WaitJob.cs -- [--timeout <minutes>] <program> [arguments]` runs the job, waits and prints the result in a few lines.

## Acceptance criteria

### Results
- [x] 1. Given a job that succeeds, then it prints one line with the seconds and the log file that holds all output, and exits with 0.
- [x] 2. Given a job that fails, then it prints the exit code, the seconds, the log file and the last 10 lines, and exits with the job's exit code.
- [x] 3. Given a job over the time limit (25 minutes unless `--timeout` says otherwise), then it and the processes under it are stopped (one whose parent had already ended may run on), it says so with the last 10 lines, and exits with 124.
- [x] 9. Given output on both streams, then in the log and in the result every line stays whole, also an unfinished last one, and is given in full however long it is. A carriage return ends a line as a line break does, the two together end one line, and in the log every line ends with a line break.

### The job
- [x] 4. Arguments reach the job unchanged, without a shell in between.
- [x] 8. The job gets no input: one that asks for some reads the end of it at once.
- [x] 7. The result counts from the end of the job itself: a process it leaves behind, still holding its output, does not delay it.

### Problems and use
- [x] 5. No program, a program that cannot be started, or a limit that is not a positive number: one line with the reason, exit 2.
- [x] 6. The writing-code-well skill says to use it: started in the background, its result read when it ends, and for a `--timeout` above the default the background command gets a longer limit than that, at most 120 minutes.
