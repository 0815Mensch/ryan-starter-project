## Story
As a member, I want my reservation to be kept when the program is restarted, so that I do not lose the tool to someone else. After a restart, reservations are gone.

## In scope
- The reservations that are there after a restart

## Out of scope
- How reservations are made and cancelled
- Reservations lost in earlier restarts

## Acceptance criteria
- [ ] Given the shed was saved with reservations, when it is loaded after a restart, then each of them is there with its tool, member and day, in the same order.
- [ ] Given a shed file saved without any reservations, such as an older one, then it still loads, with no reservations.
