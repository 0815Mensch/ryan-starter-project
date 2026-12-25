# local-run

## Description
Jobs for the local model should run without a paid session watching them. One script runs a folder of jobs on Ollama and prints one short report.

## Scope
In: `dotnet run tools/local-run/LocalRun.cs -- <job folder> [--model <name>]`, run inside a clone. Each `*.txt` file is one job.
Out: the model using tools, editing code, retries, parallel jobs.
Assumption: same settings as `tools/local-bridge/server.py` (OLLAMA_URL, LOCAL_CODER_MODEL, context 32768, temperature 0.2, no thinking).

## Acceptance criteria
- [ ] 1. Given jobs, then each prompt goes to the model and the answer is written next to it as `<job>.answer` (not `.md`: the wiki check would fail on it). It prints one line per job (ok or failed, seconds) and a last line with how many are done and where the answers are.
- [ ] 2. A job line `@<path>` is replaced by that file of the repository. A file that git ignores or that is outside the repository fails the job and is not sent.
- [ ] 3. A prompt over 73728 characters, counted with the files put in, fails the job: Ollama would cut it silently.
- [ ] 4. A failed job does not stop the others, leaves no answer file (an old one of that job is removed) and makes the exit code 1.
- [ ] 5. When Ollama cannot be reached, it says so in one line, runs no further job and exits with 1. A missing folder, or one without jobs, also gets one line and exit 1.
- [ ] 6. At the end the model is unloaded from video memory.
- [ ] 7. CLAUDE.md says to use it.

## Design
One file-based C# app with `#:property PublishAot=false` (no SDK-bound packages in its lock file), calling `/api/generate` with `stream: false`, 10 minutes a job. Tests use a stand-in Ollama on 127.0.0.1.

## Slices
1. Script, tests, CLAUDE.md line - tests: 1-6
