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
- Offer a throwaway spike when trying is cheaper than asking. With the user's yes it is the one code allowed before the design and the spec: keep it off the branch and delete it. Keeping its code is a new request that starts here again.
- If it is several independent projects, agree an order and take one at a time.

## Agree
1. Show two or three real approaches, what each costs, and your recommendation. If only one makes sense, say why.
2. Show the design: what the user will see and do, the rules that matter, what is left out. Sketch screens or flows in text.
3. Get their yes. It covers only what you showed. Build nothing but a spike before it.

In a dispatched session, ask and agree with the coordinating session, as coordinating-subagents says, not the user. With nobody to ask, take your recommendation for what is easy to change later and list it as an assumption; what is hard to undo waits.

## Then
Go on with spec-driven-development: the agreed design goes into its spec (Description, Scope, Design), with the approaches and why one won under Design, and in the PR description, since finalize cuts Design. No extra design file for one feature; a design covering more than one goes in `docs/designs`, as the wiki says.
