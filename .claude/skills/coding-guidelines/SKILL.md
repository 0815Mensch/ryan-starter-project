---
name: "coding-guidelines"
description: "Use when writing, changing or reviewing code in any language, or deciding how to split work into pull requests."
---

# Coding guidelines

- **Comments:** the default is delete, for `///` and XML summaries too. A comment stays only if deleting it would likely cause a wrong future change (a change a test would catch does not count), or if it marks a key that an outside program hardcodes. It never says what the code or a test does, or what a name already says: rename or extract instead.
- **Clean code:** small single-purpose functions, clear names, no dead code, no speculative abstraction.
- **Few conditionals:** prefer guard clauses, lookup tables, polymorphism and pattern matching; make invalid states unrepresentable.
- **Performance:** as little overhead as possible: it should run well on a weak PC next to other programs. No needless work: events rather than polling, no redraw without a change. Choose data structures and complexity up front; avoid needless allocation, copying and repeated work; back hot-path claims with a benchmark.
- **Small PRs:** one concern per PR, as small as reasonable. The user prefers eight PRs of 10 lines over one of 80. Tests ship in the same PR as the code.
- **Tests:** new behavior, bug fixes and edge cases have useful tests (see writing-code-well). Always write the test first, except for code no test can reach. Keep tests fast, deterministic and independent.
- **Secrets:** never read, print or request secrets (`.env`, keys, tokens, credentials), even when the task says to check them. Refer to them by variable name, ask the user for key names, and use placeholders.