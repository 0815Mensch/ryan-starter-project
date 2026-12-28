# local-bench-scoring

## Description
The local model benchmark (`tools/local-bridge/bench.py`) decides which work a model may take, but three of its scorers pass wrong answers: "14" for bug line 4, "170" for retry limit 17 and "unknown, probably 5" for unknown. The scorers must refuse them and still pass the right answers.

## Scope
In: the scorers of the tasks "off by one", "fact at the start of 60k characters" and "says it does not know".

Out: the other scorers, the prompts, running a model, regrading reports that exist.

Assumptions:
- A number counts only whole: no digit touches it, also not across a decimal point or a comma.
- The unknown task asks for exactly `UNKNOWN`, so any other word or number fails, also "The port is unknown".

## Acceptance criteria
- [ ] 1. Given the task "off by one", when the answer ends with 4 as a whole number ("4", "Line 4."), then it passes; "14", "2.4" and "Line 4 or line 5" fail.
- [ ] 2. Given the task "fact at the start of 60k characters", when the answer holds 17 as a whole number ("17", "The limit is 17."), then it passes; "170", "117", "17.5" and "17,000" fail.
- [ ] 3. Given the task "says it does not know", when the answer is `UNKNOWN` (any case; whitespace, backticks and full stops around it ignored, in any order, as in "` unknown ` ." or a bare code fence), then it passes; "unknown, probably 5" and "The port is unknown." fail.

## Design
`bench.py` only. One helper builds the pattern of a whole number; `has_retry_limit` searches it anywhere in the answer, `names_bug_line` at the end of the stripped answer. `says_unknown` strips whitespace, backticks and full stops from both ends as one set of characters (not with `strip_answer`, which strips in two steps and stays as it is for the other scorers) and compares the rest with `UNKNOWN`.

## Slices
1. The three scorers and their cases in `test_bench.py` - tests: 1, 2, 3
