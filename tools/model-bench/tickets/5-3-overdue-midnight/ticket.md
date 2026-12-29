## Story
As a keeper of the tool library, I want the overdue list to be right at any time of day, so that nobody is reminded too early or too late. The overdue list is wrong around midnight.

## In scope
- Which loans are on the overdue list

## Out of scope
- Late fees
- Returned loans, which stay off the list

## Acceptance criteria
- [ ] Given a tool that is not returned, when it is still its due day by the tool library's own clock, then the loan is not on the list.
- [ ] Given a tool that is not returned, when the day after its due day has begun by that clock, then the loan is on the list.
