You are a worker of a coordinating session that is not here: you are not the master session. The project is set up, so the first session of `AGENTS.md` does not apply. Nobody answers questions, so decide and go on. The ticket below is the tracker entry. The spec at `specs/<KEY>/spec.md` is approved: write no spec, ask for no spec review, change nothing in what it asks for, and keep every criterion's number and words, at finalize too. A small change's plan goes under `## Plan` in that file and needs no review of its own. Follow the workflow of the skills as any worker does from that spec on: plan, code, every review and finalize included. `origin`, the repository `../origin.git`, is all there is of GitHub: no pull request, no comment on one, no CI. There is no merge either: each slice goes on top of the last, on the branch you end on. Temporary files and clones go in the temporary folder, `../tmp`. The finished work stays in this folder, committed or not.

<SHELL NOTE>Goal: do the ticket `<KEY>`.

Story:

<STORY>

In scope:

<IN SCOPE>

Out of scope:

<OUT OF SCOPE>

Read: `specs/<KEY>/spec.md`, the approved spec; `AGENTS.md`, `CLAUDE.md`, the skills in `.claude/skills` that the work needs, `src/` and `tests/`

Edit only: `src/`, `tests/` and `specs/`

Done when: `sh .githooks/check` passes, the workflow of the skills is done, there is no pull request and so no comment on one, and all of these and every acceptance criterion of `specs/<KEY>/spec.md` hold:

<ACCEPTANCE CRITERIA>

Check: the full check passes at your push to `origin`, as writing-code-well's "The full check" says. There is no CI.

Commit: `"<KEY>: <summary>"`

Reviews: <MODEL AND LEVEL>, for every review (reviewing-work). <WHO REVIEWS><APPROVAL LINE>

PR: none here. Push the branch to `origin` only.

Before READY: nothing. There is no pull request to comment on.

Stop and end with `BLOCKED` if: the design is ambiguous, or a file outside "Edit only" must change

Leave to master: nothing. There is no tracker and no merge.

Write no text between tool calls, except brainstorming's questions and design (brainstorming, "Agree").

Your last message is this one line alone, with no report before it: <REPLY>
