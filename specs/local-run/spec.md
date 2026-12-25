# local-run

## Description
Jobs for the local model should run without a paid session watching them. `dotnet run tools/local-run/LocalRun.cs -- <job folder> [--model <name>]`, run inside a clone, runs each `*.txt` file of the folder as one job on Ollama and prints one short report. The model gets text only: it uses no tools and edits nothing.

## Acceptance criteria

### Jobs and report
- [x] 1. Given jobs, then each prompt goes to the model and the answer is written next to it as `<job>.answer` (not `.md`: the wiki check would fail on it). It prints one line per job (ok or failed, seconds) and a last line with how many are done and where the answers are. Settings are those of the local model server: `OLLAMA_URL`, `LOCAL_CODER_MODEL` or `--model`, context 32768, temperature 0.2, no thinking.
- [x] 6. At the end the model is unloaded from video memory.

### What goes into a prompt
- [x] 2. A job line `@<path>` is replaced by that file of the repository. A file that git ignores or that is outside the repository fails the job and is not sent.
- [x] 3. A prompt over 73728 characters, counted with the files put in, fails the job: Ollama would cut it silently.

### Problems and use
- [x] 4. A failed job does not stop the others, leaves no answer file (an old one of that job is removed) and makes the exit code 1.
- [x] 5. When Ollama cannot be reached, it says so in one line, runs no further job and exits with 1. A missing folder, or one without jobs, also gets one line and exit 1.
- [x] 7. AGENTS.md says to use it.
