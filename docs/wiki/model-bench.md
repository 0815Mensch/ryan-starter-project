[Wiki home](../README.md) / Model benchmark

# Model benchmark

Which model, effort level and way of working can be trusted with which kind of ticket, and what does it cost in tokens? The benchmark runs a model on invented tickets and grades the result with hidden tests. The [spec](../../specs/model-bench/spec.md) says what it does.

It is being built: [the runner](../../tools/model-bench/README.md) can run a model on a ticket with [this prompt](../../tools/model-bench/writer.md), store the result, grade it, refuse shell commands that are not on its list and flag paths outside its folder, but there are no tickets yet.

[Back to wiki home](../README.md)
