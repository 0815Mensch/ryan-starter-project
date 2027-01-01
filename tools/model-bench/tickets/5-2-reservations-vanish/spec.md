# Reservations vanish after a restart

## Description
A member who reserved a tool loses the reservation when the program is restarted: after a restart, reservations are gone, and someone else can take the tool. The goal is that the reservations the shed was saved with are there again when it is loaded after the restart.

## Scope
In scope:
- The reservations that are there after a restart.

Out of scope:
- How reservations are made and cancelled.
- Reservations lost in earlier restarts: no work is done to bring them back.

Assumptions:
- A restart means that the shed is saved to its shed file and a later run of the program loads it from that file.
- A reservation is "there" when the loaded shed holds it, next to its tools, members and loans.
- The day of a reservation is the day it was made.
- "The same order" is the order the reservations had in the shed when it was saved.
- A shed file saved without any reservations is one of two: a file with no reservations part at all, such as an older one, or a file whose list of reservations is empty.

Open decisions: none.

## Acceptance criteria
Reservations after a restart:
- [ ] 1. Given the shed was saved with reservations, when it is loaded after a restart, then each of them is there with its tool, member and day.
- [ ] 2. Given the shed was saved with several reservations, when it is loaded after a restart, then they are in the same order as when it was saved.
- [ ] 3. Given a shed file with no reservations part at all, such as an older one, when it is loaded, then it still loads, with its tools, members and loans and with no reservations.
- [ ] 4. Given a shed file saved with an empty list of reservations, when it is loaded, then it still loads, with no reservations.

What still works as before:
- [ ] 5. Given a shed saved with tools, members and loans, when it is loaded, then its tools, members and loans are there as they were saved (existing test `Assert_a_saved_state_is_read_back`).
- [ ] 6. Given there is no shed file, when the shed is loaded, then it is an empty shed (existing test `Assert_a_missing_file_is_an_empty_shed`).
- [ ] 7. Given a shed file that cannot be read as a shed, when it is loaded, then it is refused with an error (existing test `Assert_a_broken_file_is_refused`).
