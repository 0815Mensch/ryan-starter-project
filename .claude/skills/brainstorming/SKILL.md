---
name: brainstorming
description: Use when a request for something new or changed leaves open what to build or how, to agree a design with the user before a spec.
---

# Brainstorming

Adapted from the `brainstorming` skill of superpowers 7.1.0, commit 522986d (MIT License, Copyright (c) 2025 Jesse Vincent, full text in [LICENSE-superpowers](LICENSE-superpowers)).

Find out what the user wants, and why, before anything is built.

**Skip it** when the request settles what to build and there is one sensible way, or when the user says to just build it: say the choices you made.

## Look first
Read what they pointed at and the code the change touches. Never ask what the project or the conversation already answers, or reopen what they decided.

## Talk
- Start with what you understood (what, for whom, why) and what you found that bears on it, in their words. Mark your own reading as "I think".
- Ask only what changes what gets built, one question at a time. Ask why openly; give choices, with trade-offs and your pick, only after that.
- Otherwise state your call and the reason, so they can correct it.
- If it is several independent projects, agree an order and take one at a time.

## Agree
1. Show two or three real approaches, what each costs, and your recommendation. If only one makes sense, say why.
2. Show the design: what the user will see and do, the rules that matter, what is left out. Sketch screens or flows in text.
3. Get their yes. It covers only what you showed. Build nothing before it.

In a dispatched session, write the questions and the design in full in your own session, then end with one line, `BLOCKED <what you need>`, and nothing after it, so that the coordinating session sends the user there to read them.

- Only the user's yes counts, not the coordinating session's.
- With no way to reach the user, stop and say what is open.

## Then
Go on with spec-driven-development: what was agreed goes into its spec (Description, Scope, Acceptance criteria). How it is built goes into the plan's Design (writing-plans, "Design and slices"). The approaches and why one won go there too, and in a PR comment, since finalize deletes the plan. No extra design file for one feature; a design covering more than one goes in `docs/designs`, as the wiki says.
