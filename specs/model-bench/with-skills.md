# model-bench: Writer with skills

Part of the [model-bench spec](spec.md): the writer and the reviews with skills, and when the workflow was followed.

## Decided by the owner

- Reviews are done by two methods, which are compared: handoff (the runner ends the writer's session and starts a reviewer session, then a fresh fixer session, and so on; an override of the skills tells the writer to stop and ask for the review; no subagents needed) and continuous worker (the same session, with review subagents), the latter for wrappers with subagents. Claude is run the same way (30 Dec 2026).
- Where there is no separate reviewer, the same model reviews in a fresh session (30 Dec 2026).
- If handoff is as good as the continuous worker, whether a wrapper has subagents no longer matters. The report still shows the two best with and without that condition. As good means not clearly worse: handoff passes at most 2 fewer of 24 runs and its mean blind score is at most 0.5 lower, so a clearly better handoff is as good too; concluded per model class and context size, not once (30 Dec 2026).
- "Workflow followed" asks a small change for one combined review, and a larger one for plan, code with security, and final reviews (the spec review it asked for too left the writing test with SFGR-620), each finished: clean, or at the limit of 5 passes (criterion 41, SFGR-618).
- One ticket is tried before the screen, by handoff and with both local models, to see that a local model follows the override. Where one does not, the override also goes into the skill and the wrapper is tried once more; then it goes on, and its runs count as not followed (30 Dec 2026).
- With skills the writer is a sub-session (SFGR-425, 27 Dec 2026): its prompt is the worker brief of `coordinating-subagents`, filled from the ticket, and its last reply, `READY` or `BLOCKED`, is stored with the run. Nobody answers a `BLOCKED`. Grading stays by the hidden tests. The reviewers of a fallback run without skills keep the bench review prompt.
- With skills a writer may not edit what the approved spec asks for (31 Dec 2026, SFGR-620): a run whose spec file lost one of its criteria, or changed a criterion's number or words, did not follow the workflow. A ticked box does not count. Finalize may still rewrite the rest of the file.
- A fix may skip review only if a script confirms it is word for word: every changed line appears in the reviewer's text. When in doubt the answer is no. The normal workflow and the benchmark runner use the same script; handoff and continuous runs follow this one rule, checked by the runner (2 Jan 2027, SFGR-261).
- Only fixes the reviewer writes as explicit old to new `diff` blocks count, all must be applied with nothing else changed, and `review-pass` tells reviewers to write them (2 Jan 2027, SFGR-261).

## Assumptions, for the owner to change

- A `diff` block starts with `--- <path from the repository root>`; each further line is unchanged (a leading space, or an empty line), removed (`-`) or added (`+`). Lines compare exactly, indentation included. A block belongs to the finding line it follows. A block without a `-` or `+` line, or without an unchanged or removed line, is malformed.
- Every Critical and Important finding needs a block of its own, and every block of a reply given to the check is applied, one of a Minor finding too.
- A session gives the script every reply of the passes on the reviewed commit. In a handoff the runner gives it only the replies that were not clean, on purpose: a clean reply asks for no fix, so its Minor blocks need not be applied there.
- A benchmark copy does not hold the script: a writer there cannot confirm a fix, so it asks for the `fix` review.
- The runner confirms a fix in handoff runs only. In a continuous run it does not have the review's text together with the change made after it, so it confirms none, which is the "no" of the rule.
- With skills, the turn and time caps hold for a whole run, all its sessions and subagents together, for every model: 6 times the turn cap and 4 times the session time, the same for both review methods.
- A wrapper with subagents runs both review methods, the continuous worker in the finals only; one without runs the handoff only. A Claude model in Claude Code runs both. A setup with a separate reviewer uses the handoff.
- In a handoff no session has subagents. In a continuous run the review subagents run on the writer's model, for a Claude model too.
- A handoff review uses the repository's review prompt (`review-pass`), as a review subagent does. The review test uses it with skills, as kind `combined`, with the finalized spec (criterion 85) as the spec file `specs/<KEY>/spec.md`, committed before the case's change.
- "As good" counts passed runs, followed or not. Each named model is a model class of its own. Where the compared runs of a method are not 24, the same share holds: 1 in 12.
- The ticket's folder name is its key, `<KEY>`, in the brief's commit line (`3-3-loan-limit: ...`).
- With skills, the brief names the approved spec and tells the writer to write none.
- With skills, the brief's lines that name a coordinating session, a tracker, a merge, a pull request or CI say that none is here. The reviews are the workflow's (criteria 37 and 38).

## Acceptance criteria
Short here. The exact lists, flags and edge cases of each criterion are in [work/rules.md](work/rules.md) under the same number; they return to this spec when it is finalized.

### Writer with skills
- [ ] 35. Given a writer's session with skills (the first, or a fresh one after a handoff review), then its prompt is the worker brief of `coordinating-subagents` (its Prompt template), each line filled from the ticket as [rules.md](work/rules.md) says, it follows the full workflow of the copy's skills from the approved spec on (plan, code, every review; it writes no spec), leaving out only pull request, CI, tracker and answers to questions, and its last reply is one line, `READY` or `BLOCKED <what it needs>` (in a handoff also `REVIEW`, criterion 37), stored with the run. The brief's line on when to stop names a file outside the folders it may edit, not an ambiguous design: nobody answers, so the writer decides and goes on. The copy's `AGENTS.md` asks for no other line (criterion 46). The runner never answers a `BLOCKED`: the run ends there, and it is graded by the hidden tests like any other run. Where the one-ticket trial needed the override in the `reviewing-work` skill for a wrapper, every later handoff run of that wrapper, with every model, has it in its copy, and it is part of their key. No session reviews its own work: a review is another session or a subagent. Without skills nothing changes, and reviewers keep the bench review prompt and its verdict. Only a session under the shell list of criterion 12 (a Claude model without `--builds bwrap`) gets the brief's note that its shell may refuse commands and what to do instead; every other writer's brief lacks the note and is otherwise the same.
- [ ] 97. (The number follows criterion 96.) Given a writer's last reply written a little differently (other case, markdown, symbols, a label such as `Status:`, a few plain words around it, or more text on later lines), then it is read as `READY`, `BLOCKED` or `REVIEW`. One that says two of them or none, or that takes its `READY` back or puts it under a condition, is not read. Whether `READY` is true is not read from the reply: the hidden tests and the reviews show it.
- [ ] 37. (The number follows criterion 36.) Given a setup with skills and the handoff, then the writer starts no reviewer. Where the workflow asks for a review, its session ends with one line, `REVIEW` with the kind, the spec and the range. The runner starts a fresh reviewer session (the setup's reviewer, else the same model) with the review prompt of `reviewing-work`, and after it a fresh writer session that gets the brief and the findings and goes on, until `READY`, `BLOCKED` or a cap. A reviewer of work on an approved spec is told that the spec is approved. The fix of a Critical or Important finding gets a `fix` review unless the fix check says it is word for word: where the writer asks for none, the runner checks the fix and else runs the review.
- [ ] 38. Given a setup with skills and a continuous worker, then one writer session does the whole work, and its reviews are subagents of it on its own model, each told that an approved spec is approved. It is refused for a wrapper without subagents and for a setup with a separate reviewer.
- [ ] 41. Given a finished run with skills, then the runner records whether it followed the workflow. It did when all of these hold:
  - its last reply is `READY`, or `BLOCKED` at the review limit (below);
  - it had the reviews of its size (asked for in a handoff, started as subagents in a continuous run), each finished;
  - its `specs/<KEY>/spec.md` still has every criterion of the approved spec, with its number and words; a ticked box does not count.

  How the reviews count:

  - **Sizes.** A small change, under 200 changed lines, not counting tests and `.md` files, needs `combined`; a larger one needs `plan`, a code review and `final`, and a small change that had these counts too (30 Dec 2026). The code review is `code` with `security`, as `reviewing-work` asks for a change that is not `combined`; where there is no `code` pass, a larger change needs two `combined` reviews, one for each of two slices or more.
  - **Finished.** A review is finished when it ended clean or reached the limit of 5 passes, its first pass, its `fix` passes and, for `code`, the `security` review counted together. A finding fixed without a `fix` pass leaves its review not clean, unless the runner confirmed the fix as word for word (criteria 90 and 91). For a wrapper read at the proxy, two reviews with the same prompt count as one.
  - **At the limit.** A run whose last review is not clean at its fifth pass and that ends `BLOCKED` there followed the workflow if the reviews of its size up to that one are there and finished: a fifth pass that is not clean never makes a run not followed (SFGR-618).

  Rankings with skills count runs that passed and followed; reports show passed but not followed in a column of its own. The one-ticket trial uses the same flag.

### Word-for-word fix check

- [ ] 86. Given a fix that is every `diff` block of the reviews applied to the reviewed commit, and nothing else, then the script says it is word for word.
- [ ] 87. Given a fix with a changed word, an extra line, a block applied only in part, a block left out, or a change in a file no block names, then the script says no. Code a review quotes outside a `diff` block counts for nothing.
- [ ] 88. Given a block whose old text (its unchanged and removed lines) is not in its file, as whole consecutive lines, exactly once, or overlaps another block's, then the script says no.
- [ ] 89. Given a change that creates, deletes or renames a file, changes a file's mode or changes nothing, then the script says no. It also says no when a Critical or Important finding has no block, when a review lacks its findings or verdict or has a findings line that is neither a finding nor `none`, when a block is malformed, and when it cannot read the change or the review.
- [ ] 90. Given a handoff run in which the writer's change after a review that was not clean is word for word and the writer asks for no `fix` review, then the runner runs none and counts that review as finished. For any other change it runs the `fix` review itself where criterion 37 asks for one.
- [ ] 91. Given a continuous run, then the runner confirms no fix: a review under 5 passes left not clean without a `fix` pass is not finished.
- [ ] 92. Given a session that reads `reviewing-work`, then it learns that a fix skips its `fix` pass only when the script confirms it, and how to start the script on the reviewer's reply, unchanged; given a reviewer that reads `review-pass`, then it learns to write a fix it can give exactly as a `diff` block.
