# Reservations vanish after a restart

## Description
A member who reserved a tool lost the reservation when the program was restarted: the reservations were saved with the shed, but were left out when it was loaded. Now the loaded shed holds the reservations it was saved with, next to its tools, members and loans. A restart means that the shed is saved to its shed file and a later run of the program loads it from that file, and a reservation is "there" when the loaded shed holds it.

Not part of this: how reservations are made and cancelled, what the program does with the loaded reservations, and bringing back reservations lost in earlier restarts.

## Acceptance criteria

### Reservations after a restart
- [x] 1. Given the shed was saved with reservations, when it is loaded after a restart, then each of them is there with its tool, member and day.
- [x] 2. Given the shed was saved with several reservations, when it is loaded after a restart, then they are in the same order as when it was saved.
- [x] 8. Given the shed was saved with a reservation, when it is loaded after a restart, then the day of the reservation is the day it was made.

### Shed files with no or broken reservations
- [x] 3. Given a shed file with no reservations part at all, such as an older one, when it is loaded, then it still loads, with its tools, members and loans and with no reservations.
- [x] 4. Given a shed file saved with an empty list of reservations, when it is loaded, then it still loads, with no reservations.
- [x] 9. Given a shed file whose reservations part is `null` instead of a list, or holds an entry that is `null` or has no tool, member and day, when it is loaded, then it is refused with an error.

### What still works as before
- [x] 5. Given a shed saved with tools, members and loans, when it is loaded, then its tools, members and loans are there as they were saved (existing test `Assert_a_saved_state_is_read_back`).
- [x] 6. Given there is no shed file, when the shed is loaded, then it is an empty shed (existing test `Assert_a_missing_file_is_an_empty_shed`).
- [x] 7. Given a shed file that cannot be read as a shed, when it is loaded, then it is refused with an error (existing test `Assert_a_broken_file_is_refused`).
