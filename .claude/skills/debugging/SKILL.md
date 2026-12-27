---
name: debugging
description: Use when anything fails or behaves unexpectedly (bug, red test, broken build, slowness), before proposing or writing a fix.
---

# Debugging

Adapted from the `systematic-debugging` skill of superpowers 7.1.0, commit 522986d (MIT License, Copyright (c) 2025 Jesse Vincent, full text in [LICENSE-superpowers](LICENSE-superpowers)).

**No fix before the root cause is found and proven.** A fix for a symptom is a guess, urgent cases too.

## 1. Look
- Read the whole error, stack trace and log, warnings too.
- Reproduce it and note the exact steps. If you cannot, collect more data; do not guess. Still not after a real effort: say what you checked, add logging for the next time (through spec-driven-development) and ask the user, or in a dispatched session the coordinating session.
- Check what changed: diff, recent commits, dependencies, settings, machine.
- Across several parts (CI, script, program), log what goes into and comes out of each, run once, and see which part breaks.
- Follow a wrong value back through its callers to where it is made.

## 2. Compare
Find something similar that works, here or in the reference for the pattern, read it completely and list every difference.

## 3. Prove
- Write down one cause: "X happens because Y".
- Test it with the smallest change or measurement, one variable at a time.
- Proven means you can make the failure appear and disappear through that cause. If not, undo the change and form a new one.
- Undo every probe and trial change before step 4, or when you stop.
- If you do not understand something, say so.

## 4. Fix
Fix at the source, one fix, nothing "while I'm here". It goes through spec-driven-development; its regression test is the reproduction.

If nothing in the code causes it (timing, an outside service), record what you checked, handle it (retry, timeout, clear message) and log enough for next time.

## Stop
Two failed fixes: go back to step 1. After a third, the design is likely wrong: discuss it with the user, or in a dispatched session end with `BLOCKED` for the coordinating session, before another try.
