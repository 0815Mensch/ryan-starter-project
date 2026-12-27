[Wiki home](../README.md) / Model benchmark

# Model benchmark

Which model, effort level and way of working can be trusted with which kind of ticket, and what does it cost in tokens? The benchmark runs a model on invented tickets and grades the result with hidden tests. The [spec](../../specs/model-bench/spec.md) says what it does.

It is being built: [the runner](../../tools/model-bench/README.md) can run a model on a ticket with [this prompt](../../tools/model-bench/writer.md), grade the work, store the result and test a ticket itself.

## Tickets

The tier is the difficulty, from 1 (a one-line bug) upwards.

| Ticket | Tier |
|---|---|
| [A return on the due day is free](../../tools/model-bench/tickets/1-1-due-day-fee/ticket.md) | 1 |
| [Search finds a tool whatever the capitals](../../tools/model-bench/tickets/1-2-search-capitals/ticket.md) | 1 |
| [A returned tool can be borrowed again](../../tools/model-bench/tickets/1-3-returned-tool/ticket.md) | 1 |
| [A member holds at most 3 tools](../../tools/model-bench/tickets/3-3-loan-limit/ticket.md) | 3 |

[Back to wiki home](../README.md)
