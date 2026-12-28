# local-bench-scoring

## Description
The local model benchmark (`tools/local-bridge/bench.py`) decides which work a model may take, so the scorers of the tasks "off by one", "fact at the start of 60k characters" and "says it does not know" must refuse wrong answers and still pass the right ones.

## Acceptance criteria
A number counts only whole: no digit touches it, also not across a decimal point or a comma.

- [x] 1. Given the task "off by one", when the answer ends with 4 as a whole number ("4", "Line 4."), then it passes; "14", "2.4" and "Line 4 or line 5" fail.
- [x] 2. Given the task "fact at the start of 60k characters", when the answer holds 17 as a whole number ("17", "The limit is 17."), then it passes; "170", "117", "17.5" and "17,000" fail.
- [x] 3. Given the task "says it does not know", when the answer is `UNKNOWN` (any case; whitespace, backticks and full stops around it ignored, in any order, as in "` unknown ` ." or a bare code fence), then it passes; any other word or number fails, as in "unknown, probably 5" and "The port is unknown.".
