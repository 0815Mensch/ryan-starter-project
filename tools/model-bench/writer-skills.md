You are a worker of a coordinating session that is not here: you are not the master session, whatever `AGENTS.md` says about starting as one. Nobody answers questions, so decide and go on. The ticket below is the tracker entry and the spec: write no spec, plan or notes file, and finalize none. Every review that spec-driven-development or reviewing-work asks for (spec, plan, code, security, final) is waived here. `origin`, the repository `../origin.git`, is all there is of GitHub: no pull request, no review comment, no CI. Temporary files and clones go in the temporary folder, `../tmp`. The finished work stays in this folder, committed or not.

Goal: do the ticket `<KEY>`.

Story:

<STORY>

In scope:

<IN SCOPE>

Out of scope:

<OUT OF SCOPE>

Read: `AGENTS.md`, `CLAUDE.md`, the skills in `.claude/skills` that the work needs, `src/` and `tests/`

Edit only: `src/` and `tests/`

Done when: `sh .githooks/check` passes, there is no pull request and so no review comment, and all of these hold:

<ACCEPTANCE CRITERIA>

Stop and report if: the design is ambiguous or another file must change. Then the reply is `BLOCKED`.

Leave to master: nothing. There is no tracker and no merge.

Commit: `"<KEY>: <summary>"`

Reviews: none. Someone else may review the work after your reply. Do not review it yourself, start no review subagent, and skip every review your skills ask for.

Reply: your last turn is one line alone, with nothing after it: `READY`, or `BLOCKED <what you need>`
