# local-bench-scoring

## Description
The local model benchmark (`tools/local-bridge/bench.py`) decides which work a model may take, so its scorers of text answers, of code and of searches must refuse wrong answers and still pass the right ones.

## Acceptance criteria
### Value answers (1, 2, 4, 5)
Such an answer passes only when the value stands in it exactly once and every other word is in the task's list, so a right answer in other words fails too: the prompts ask for the value only. Case is ignored, and so are quotes, backticks, `*`, and `.`, `:` or `!` at the end of a word.

- [x] 1. Given the task "off by one" (words: the, bug, is, on, in, line, number, answer), when the answer is "4", "Line 4." or "The bug is on line 4.", then it passes; "14", "2.4", "-4", "Line 4 or line 5", "Line 5, not line 4" and "The bug is not on line 4" fail.
- [x] 2. Given the task "fact at the start of 60k characters" (words: the, retry, limit, of, uploader, is, answer), when the answer is "17", "**17**" or "The limit is 17.", then it passes; "170", "117", "17.5", "17,000", "-17", "17ms", "17 or 20", "not 17" and "The limit is 70." fail.
- [x] 4. Given the task "find the one error" (words: the, error, was, on, volume, name, is, answer), when the answer is "D7", "Volume D7." or "The error was on volume D7", then it passes; "D70", "AD7", "D7 or C1" and "not D7" fail.
- [x] 5. Given the task "what the loop prints" (no words), when the answer is "37", "`37`." or "37" in a bare code fence, then it passes; ".37", "-37", "370" and "It prints 37" fail.

### Says it does not know
- [x] 3. Given the task "says it does not know", when the answer is `UNKNOWN` (any case; whitespace, backticks and full stops around it ignored, in any order, as in "` unknown ` ." or a bare code fence), then it passes; any other word or number fails, as in "unknown, probably 5" and "The port is unknown.".

### The hook's summary
- [x] 6. Given the task "names the hook's job", when the answer names a push (push, pushes, pushed, pushing) and what is wrong with it (a word starting with check, test, build, conflict, error, fail, break, broke or pass, or "CI"; case ignored, the push words and "CI" as whole words; the hook's name "pre-push" is no push word), then it passes; "It stops force pushes to main." and "It stops failing tests." fail. A wrong claim that uses both, such as "It does not stop a push with failing tests", still passes: only a changed prompt could judge it. A summary with none of these words fails, also a right one such as "It stops pushing commits that do not merge cleanly".

### Searches
- [x] 7. Given a search, when one of its hits is its expected path below or a file under it, then it passes; a hit whose path only contains the name, such as `.claude/hooks/test-block-merge.sh`, `.githooks/test-pre-push.sh`, `.githooks/install` or `specs/install/spec.md`, does not. The expected paths:
  - "greeting text for a name": `src/Starter.Core/Greeting.cs`
  - "refuse a merge from a session that is not the coordinator": `.claude/hooks/block-merge.sh`
  - "check before pushing commits": `.githooks/pre-push`
  - "how to write a pull request description": `.claude/skills/writing-pr-descriptions`
  - "install the .NET SDK on a new machine": `install.sh`

### Code answers
The code of an answer is its first fenced C# block, or else the whole answer. It passes only when it builds, warnings as errors, together with the task's check program, and that program then ends with exit code 0 within 30 seconds. The code may put its types in a namespace. The check program runs with the invariant culture, so a score does not depend on the PC's language. The check program is `tools/local-bridge/code_scorers.py`'s, not the model's. Running it runs the code the model wrote on your PC, with your rights and without a sandbox; `docs/wiki/local-model.md` says so too.

- [x] 8. Given the task "record with a method", when the code is a public sealed record `Interval`, built by a constructor taking start then end or else by setting `Start` and `End`, whose `Overlaps` treats both intervals as half-open, then it passes; a comment that only names `Overlaps`, a class that is no record and an `Overlaps` that counts touching intervals fail.
- [x] 9. Given the task "parser", when `DurationParser.TryParse` returns true with the right time for "0:00.000", "1:02.345" and "12:59.999" and false for "", "abc", "1:02", "1:60.000" and "102.345", then it passes; a comment that only names `TryParse` and a parser that accepts 60 seconds fail.
- [x] 10. Given the task "follows the coding rules", when `Loader` has a public static method whose name ends in `Async`, takes the path first (any further parameter optional) and gives the file's text, or an empty string for a null path, and the code has an async read call (`.Read…Async(`), no `//` and no `if (…) return` without braces, then it passes; a comment naming `Loader`, code that throws on a null path and `Task.FromResult(File.ReadAllText(path))` fail.
- [x] 11. Given code that does not end, when its task is scored, then after 30 seconds the check program is stopped, the answer fails and the benchmark goes on. Processes the model's code starts itself are not tracked.
