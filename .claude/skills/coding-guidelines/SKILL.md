---
name: "coding-guidelines"
description: "Use when writing, changing or reviewing code in any language, or deciding how to split work into pull requests."
---

# Coding guidelines

- **Comments:** none by default. Allowed only when deleting the comment would likely cause a wrong future change, such as a non-obvious constraint or the reason for a surprising choice. Never restate what the code does; rename or extract instead.
- **Clean code:** small single-purpose functions, clear names, no dead code, no speculative abstraction.
- **Few conditionals:** prefer guard clauses, lookup tables, polymorphism and pattern matching; make invalid states unrepresentable.
- **Performance:** no needless work: events rather than polling, no redraw without a change. Choose data structures and complexity up front; avoid needless allocation, copying and repeated work; back hot-path claims with a benchmark.
- **Small PRs:** one concern per PR, as small as reasonable: eight PRs of 10 lines beat one of 80. Tests ship in the same PR as the code.
- **Tests:** new behavior, bug fixes and edge cases have useful tests (see writing-code-well). Write the test first where practical. Keep tests fast, deterministic and independent.
- **Secrets:** never read, print or request secrets (`.env`, keys, tokens, credentials), even when the task says to check them. Refer to them by variable name and ask the user for key names.