# 5-1-charged-twice: A late loan is charged its late fee only once

## Description

A member says they were charged twice for one late drill. A member must pay the late fee of a loan only once, so that they pay no more than they owe. This spec says what a member is charged for a tool brought back late: the late fee of that loan, one time, and nothing for a loan brought back on time.

## Scope

In scope:

- What a member is charged for a tool brought back late.

Out of scope:

- The amount of the late fee. It stays as it is today.
- Paying back what was already charged too much. Balances that are too high today stay as they are.

Assumptions:

- A loan is one lending of one tool to one member, from the day it is lent to the day it is brought back. Lending the same tool again starts a new loan.
- The borrower of a loan is the member the tool was lent to for that loan. Nobody else is charged for it.
- A tool is brought back late when it comes back after the loan's due day. On the due day or before it, it is on time. This is as today.
- "Charged" means that the late fee is added to the borrower's fee balance. "Charged once" means that the balance rises by the late fee of that loan one time.
- An action of the shed means, in this spec, the actions on a tool: it is lent, brought back or reserved. An attempt that the shed refuses counts as an action too.
- A loan that was already returned when it is put back into the register counts as settled and is never charged.

Open decisions: none.

## Acceptance criteria

The late fee of a loan:

- [ ] 1. Given a tool on loan, when it is brought back late, then its borrower is charged the late fee of that loan once.
- [ ] 2. Given a loan that has been charged its late fee, when any action of the shed follows with the same tool (it is lent, brought back or reserved, accepted or refused, on the same day or a later one), then that loan is never charged again: the borrower's balance rises only by the late fees of other loans.
- [ ] 3. Given a loan that has been charged its late fee, when any action of the shed follows with another tool (it is lent, brought back or reserved, accepted or refused, on the same day or a later one), then that loan is never charged again: the borrower's balance rises only by the late fees of other loans.
- [ ] 4. Given a tool on loan, when it is brought back on time, then its borrower is never charged a late fee for that loan: neither on that day nor after any later action of the shed, accepted or refused.
- [ ] 5. Given a tool whose earlier loan has ended, charged or not, when the same tool is lent again and brought back late, then the borrower of the new loan is charged the late fee of the new loan once.

What still works as before:

- [ ] 6. Given a tool on loan, when it is brought back three days late, then its borrower's balance rises by 150 cents, the same amount as today (existing test `Assert_a_late_return_is_charged`).
- [ ] 7. Given a member with two tools on loan, when both are brought back late, then the late fees of both loans add up on that member's balance (existing test `Assert_two_late_returns_add_up`).
- [ ] 8. Given a tool that is not on loan, when it is brought back, then the return is refused as today (existing test `Assert_returning_an_unlent_tool_is_refused`).
