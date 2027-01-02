# model-bench: Screen round and finals

Part of the [model-bench spec](spec.md): the wrappers for local models, the screen round and the finals.

## Decided by the owner

- All six wrappers are screened first: the screen tickets, 1 run per ticket, with skills by handoff (without skills too until SFGR-642). The finals are the top two, plus a third if it is close: 2 more repeats of both (so 3, the screen run counts) and 3 runs as a continuous worker where the wrapper has subagents (30 Dec 2026; this replaces 3 runs for all six, with skills by both review methods, of the same day, and "only the two best with skills" of 27 Dec 2026). The other wrappers get their subagents only after the screen and only as finalists; the rest of with-skills support is built for all of them before it (30 Dec 2026).
- The comparison is meant to run with two local models, one stronger and one weaker, which the owner names. Later model tests use only the winning wrapper (30 Dec 2026).
- Between wrappers with the same number of passed runs, a free, open-source wrapper comes before Claude Code; then the fewest tokens over the passed runs decide (27 Dec 2026; "over the passed runs" 30 Dec 2026).
- The screen and the finals use one tier 2, two tier 3 and one tier 4 ticket, no tier 1 (30 Dec 2026). The review cases may stay on their tickets (since SFGR-703 they are of all 15 tickets).

## Assumptions, for the owner to change

- The screen round and the finals use one tier 2, two tier 3 and one tier 4 ticket, the screen tickets: `2-1-opening-hours`, `3-1-tool-condition`, `3-3-loan-limit`, `4-1-reservation-queue`. The first run stays on the tier 1 tickets and `3-3-loan-limit`; the review cases are of all 15 tickets.
- The screen round and the finals run with thinking off and a context of at least 64000 tokens, on the same four screen tickets. Neither has a separate reviewer.
- A counted run is a run with skills that passed and followed the workflow. A third finalist is close with at most 1 counted run fewer than the second, over the screen's runs with skills and all named models. There are never more than three finalists, and a wrapper with no counted run is none: with one passer it is the only finalist, with none there are no finals and no new winner.
- The finalists are ordered by the same tie rules as the winner (criterion 21), with tokens counted over the runs with skills. Subagents are no condition, so if no finalist has them, the two review methods are compared on the Claude setups only. Beside the finalists the finals report names the first two that can have subagents by the table in work/rules.md, which nothing runs on; for a wrapper that is no finalist that is not tried.
- Only the finals name a winner, one, among the finalists and from their 3 handoff runs. A later setup uses it, with skills or in the fallback without them.
- Skills are built in all six wrappers before the screen, subagents after it in the finalists that can give them. What each needs is in [work/rules.md](work/rules.md), "With skills in another wrapper"; what is not yet checked there is checked when it is built.
- Such a wrapper uses its own general subagent; the repository's agent types are not translated, which `reviewing-work` allows.
- The winner is taken from the handoff runs, which every wrapper has. A later setup with skills uses the handoff unless it names the other method.
- The one-ticket trial runs `3-3-loan-limit` once by handoff, with each of the two local models, in every wrapper. It judges the runs by the flag of criterion 41.

## Acceptance criteria
Short here. The exact lists, flags and edge cases of each criterion are in [work/rules.md](work/rules.md) under the same number; they return to this spec when it is finalized.

### Screen round
Number 17 is not used since SFGR-642 (it was the screen without skills). Numbers 31 to 33 follow criterion 30: numbers are never changed.
- [ ] 31. Given `--wrappers-skills` with a list of wrappers and a list of local models, then each wrapper runs each model once on each of the four screen tickets with skills, by handoff and without a separate reviewer, everything else the same. A Claude model is refused, and so is a call that names no model.
- [ ] 18. Given a session of a local model, then inside its sandbox no command or path is restricted, and the wrapper has no user settings, instruction files of the user, memory, MCP or web.
- [ ] 19. Given a local model, then of the model server's failures only these stop the runner: it cannot be reached, it stops, or it cannot load the model. An error the model's output causes fails the run. A prompt the server refuses as too long is the context limit, and no wrapper reaches the server in a way that cuts a prompt without saying so. Each wrapper is probed for compaction: at a context of 64,000, after several turns and then an answer that reports 60,000 input tokens, its next request asks for a summary or no longer holds one of the earlier messages.
- [ ] 20. Given a `--wrappers-skills` call has made its runs, then its report shows per wrapper and model the passed runs, failures per reason, turns and tokens, counted alike for every wrapper, the runs without skills of criterion 61 apart, and per wrapper the API, tool names and sampling fields of its runs' first requests.
- [ ] 21. Given the screen round, then the wrappers are ordered by counted runs with skills (passed and followed the workflow) over all named models; in a tie a free, open-source wrapper (OpenCode, Codex CLI, Pi, Qwen Code, Goose) comes before Claude Code, and among those the one with the fewest tokens over its counted runs comes first. Runs without skills count in no order. The finalists are the first two with a counted run, and the third if it has one and at most 1 fewer than the second. The screen report names no winner.
- [ ] 32. Given a session of a local model with skills, in any wrapper, then it has the copy's instructions and skills. In a continuous run it can also start subagents with a context of their own, which run on that local model in the same sandbox. A wrapper that cannot give subagents runs the handoff only. A wrapper other than Claude Code gets its subagents only as a finalist, after the screen.
- [ ] 33. Given a `--wrappers-skills` call has made its runs, then its report shows what criterion 20 shows, the number of reviews, and apart from the counted runs those that passed but did not follow the workflow. It names no winner.

### Finals
Numbers 39 and 40 follow criterion 38.
- [ ] 39. Given `--finals` with the screened wrappers and local models, then each finalist of criterion 21 runs each model on each of the four screen tickets 2 more times by handoff (the screen run is the first of 3) and, where it has subagents, 3 times as a continuous worker. While a screen result with skills is missing or outdated it makes no run, and so while a finalist's subagents are not yet built or ruled out; it then names the finalists. It skips a model for which no finalist passed a screen run. It is refused as criterion 31 refuses, and with fewer than two wrappers.
- [ ] 40. Given a `--finals` call has made its runs, then its report shows the screen order, the finalists and, per finalist, what criteria 20 and 33 show for its 3 runs, the two review methods side by side. It records one winner, by the order of criterion 21 over the finalists' handoff runs. With a missing handoff result or no counted run it names none and leaves an earlier record as it was. The report says what was skipped. It shows the mean blind score per method and says, per model class and context size, whether handoff was as good as the continuous worker: at most 2 fewer passed runs of 24 and a mean blind score at most 0.5 lower. A later setup with a local model that names no wrapper uses this winner, or Claude Code while there is none.
