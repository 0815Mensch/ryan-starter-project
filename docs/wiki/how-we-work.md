[Wiki home](../README.md) / How we work

# How we work

A coding assistant does the coding. Who accepts a pull request is written in the coordinating skill. The rules are skills in `.claude/skills`.

| Skill | What it says |
|---|---|
| [Coordinating subagents](../../.claude/skills/coordinating-subagents/SKILL.md) | How the master session splits work and reports |
| [Merging](../../.claude/skills/coordinating-subagents/merging.md) | What the master session may merge, and how |
| [Daily check](../../.claude/skills/coordinating-subagents/daily-check.md) | How the master session reads and answers comments on open pull requests, once a day |
| [Worker environments](../../.claude/skills/coordinating-subagents/worker-environments.md) | Which tools a worker may lack, and how a new worker environment is proposed |
| [Spec-driven development](../../.claude/skills/spec-driven-development/SKILL.md) | The phases of every code change |
| [Coding guidelines](../../.claude/skills/coding-guidelines/SKILL.md) | How code looks and how work is split into pull requests |
| [Clean C#](../../.claude/skills/coding-guidelines/clean-csharp.md) | The strict C# standards, with a bad and a good example where review checks the rule |
| [Clean shell](../../.claude/skills/coding-guidelines/clean-shell.md) | The same standards for shell scripts and hooks |
| [Clean Python](../../.claude/skills/coding-guidelines/clean-python.md) | The same standards for Python, with PEP 8 names |
| [Brainstorming](../../.claude/skills/brainstorming/SKILL.md) | Agree a design with the user before a spec |
| [Debugging](../../.claude/skills/debugging/SKILL.md) | Find and prove the root cause before fixing |
| [Writing plans](../../.claude/skills/writing-plans/SKILL.md) | The format of an implementation plan |
| [Writing code well](../../.claude/skills/writing-code-well/SKILL.md) | Test first, accessibility, test layers, checklist before review |
| [Reviewing work](../../.claude/skills/reviewing-work/SKILL.md) | Who reviews what, and when a review is clean |
| [Review pass](../../.claude/skills/review-pass/SKILL.md) | The instructions one reviewer gets |
| [Review kinds](../../.claude/skills/review-pass/kinds.md) | The part of the review instructions for each kind except docs |
| [Review and proof comments](../../.claude/skills/reviewing-work/comment-layouts.md) | The layout and an example of the review and proof comments on a PR |
| [Reviewer](../../.claude/agents/reviewer.md) | The agent type a review runs as: no edit or subagent tools |
| [Text reviewer](../../.claude/agents/text-reviewer.md) | The same for a review of a docs change |
| [Handling PR feedback](../../.claude/skills/handling-pr-feedback/SKILL.md) | How review comments are answered |
| [Project setup](../../.claude/skills/project-setup/SKILL.md) | The first session in a project copied from the starter: setup steps one at a time |
| [Handling tickets](../../.claude/skills/handling-tickets/SKILL.md) | Epics, stories and statuses |
| [Writing PR descriptions](../../.claude/skills/writing-pr-descriptions/SKILL.md) | PR template, test steps and proof |
| [How to test](../../.claude/skills/writing-pr-descriptions/how-to-test.md) | Test steps for a person |
| [Pictures](../../.claude/skills/writing-pr-descriptions/pictures.md) | Screenshots and GIFs for a pull request |

[AGENTS.md](../../AGENTS.md) is what a coding assistant reads first: it points to these skills. [CLAUDE.md](../../CLAUDE.md) only imports it, for Claude Code.

[Back to wiki home](../README.md)
