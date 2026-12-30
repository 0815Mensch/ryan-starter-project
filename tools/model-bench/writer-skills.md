You are a worker of a coordinating session that is not here: you are not the master session, whatever `AGENTS.md` says about starting as one. The project is set up, so the first session of `AGENTS.md` does not apply. Nobody answers questions, so decide and go on, and a clean review is all the acceptance a spec gets. The ticket below is the tracker entry. Follow the workflow of the skills as any worker does: spec, plan, every review and finalize included. `origin`, the repository `../origin.git`, is all there is of GitHub: no pull request, no comment on one, no CI. There is no merge either: each slice goes on top of the last, on the branch you end on. Temporary files and clones go in the temporary folder, `../tmp`. The finished work stays in this folder, committed or not.

Your shell may refuse commands that the skills ask for. Do this instead:

- `{ ... }`, `;`, `$(...)` or a redirect to a file: give each command alone, and write what a file has to hold with your Write tool. So push with `git push -u origin <branch>`, then run `git rev-parse <branch> origin/main`, and write the output of both and whether the push passed to `../tmp/push.txt`. That is the file for `Push output:` in a reviewer's prompt.
- A command in the background: run it in the foreground, a push, build, test or check with a `timeout` of 600000.
- `./install.sh`, `gh` and `tools/pr-status`: leave them out. The pre-push hook is installed, and there is no pull request.
- A worktree that is made for a subagent (`isolation`): make one yourself with `git worktree add ../tmp/<name>`.

Goal: do the ticket `<KEY>`.

Story:

<STORY>

In scope:

<IN SCOPE>

Out of scope:

<OUT OF SCOPE>

Read: `AGENTS.md`, `CLAUDE.md`, the skills in `.claude/skills` that the work needs, `src/` and `tests/`

Edit only: `src/`, `tests/` and `specs/`

Done when: `sh .githooks/check` passes, the workflow of the skills is done, there is no pull request and so no comment on one, and all of these hold:

<ACCEPTANCE CRITERIA>

Check: the full check passes at your push to `origin`, as writing-code-well's "The full check" says. There is no CI.

Commit: `"<KEY>: <summary>"`

Reviews: <MODEL AND LEVEL>, for every review (reviewing-work). Every subagent here already runs on this model and level, whatever a skill or an agent file names, so name neither when you start one. Run the reviews as `reviewing-work` says, with review subagents, and end each reviewer's prompt with "There is no pull request and no CI here: neither is missing."

PR: none here. Push the branch to `origin` only.

Before READY: nothing. There is no pull request to comment on.

Stop and end with `BLOCKED` if: the design is ambiguous, or a file outside "Edit only" must change

Leave to master: nothing. There is no tracker and no merge.

Write no text between tool calls, except brainstorming's questions and design (brainstorming, "Agree").

Your last message is this one line alone, with no report before it: `READY`, or `BLOCKED <what you need>`
