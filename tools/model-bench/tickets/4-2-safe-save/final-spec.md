# Safe save

## Description
A save that is cut off must not destroy the shed file, or the loans are lost. Before this change `ShedStore.Save` wrote the new state straight over the shed file, and a save that was cut off left a file that `Load` refuses. Now a save that is cut off leaves the state before it readable.

A save is cut off when writing stops halfway: a call of the `writeAllBytes` given to the store has written only part of the bytes and throws. Not covered: a loss of power, where a finished write has not reached the disk yet; two saves at the same time; repairing a shed file that is already broken.

## Acceptance criteria

### A save that stops halfway
- [x] 1. Given a saved shed, when writing stops halfway through the first write of the next save, then `Load` gives the state before that save.
- [x] 2. Given no save has succeeded yet, when writing stops halfway through the first write of the first save, then `Load` gives an empty shed.
- [x] 3. Given writing stops halfway at any write of a save, then `Save` passes the exception on.
- [x] 4. Given writing stops halfway at any write of a save, also when the save before it stopped halfway, whether the program went on or ended there, then `Load` gives a complete state: the one before the save (an empty shed if `Load` gave one before the save) or the new one.
- [x] 5. Given writing stops halfway at any write of a save, when the program ended there, then `Load` gives what criteria 1, 2 and 4 say for that write.
- [x] 6. Given a save stopped halfway, whether the program went on or ended there, when the next save succeeds, then `Load` gives the state of that next save.
- [x] 15. Given writing stops halfway at any write of a save, then `Load` gives the state before that save and never the new one: the same tools, members and loans as `Load` gave just before that save.
- [x] 16. Given writing stops halfway at any write of a save, then the caller of `Save` gets the very exception that `writeAllBytes` threw.
- [x] 17. Given a write that stops halfway leaves at the path it was given a file with only a first part of the bytes, of any length below the whole, also empty, and nothing of what the path held before, then the criteria about a save that stopped halfway hold.
- [x] 18. Given a save stopped halfway, when the same store is used further after `Save` threw ("the program went on"), or when nothing ran after the write threw and a new store for the same shed file loads or saves the folder as the stopped write left it ("the program ended there"), then `Load` and the next save give the same in both cases: `Save` does nothing after the write threw.

### The folder of the shed file
- [x] 7. Given no save stopped halfway before it, when a save succeeds, then the folder of the shed file holds the shed file and nothing else.
- [x] 8. Given a save stopped halfway, whether the program went on or ended there, when the next save succeeds, then the folder of the shed file holds the shed file and nothing else.
- [x] 9. Given a save, succeeded or stopped halfway, then every path it gave to `writeAllBytes` lies in the folder of the shed file.
- [x] 10. Given a save, succeeded or stopped halfway, whether the program went on or ended there, when the folder of the shed file is moved to another place and a store for the shed file there loads, then `Load` gives the same state as at the old place.
- [x] 19. Given a save stopped halfway, then the folder of the shed file holds nothing but the shed file, if there was one, and the file the save was writing, which `Save` does not remove.

### How a save writes
- [x] 11. A save writes file content only through that `writeAllBytes`; copying a file counts as writing.
- [x] 20. Given a save, succeeded or stopped halfway, then it makes one write: it calls that `writeAllBytes` once. "The first write" and "any write" of a save are that one write.
- [x] 21. Given a save, succeeded or stopped halfway, then its write goes to a second file in the folder of the shed file, and not to the shed file itself.
- [x] 22. Given the write of a save has finished, then the save renames the written file to the shed file, in place of the shed file before it; renaming a file is not writing.
- [x] 23. Given a store created without a `writeAllBytes`, then a save writes with `File.WriteAllBytes`, and the criteria hold for it in the same way.

### What stays as it was
- [x] 12. Given a shed file that is broken although no save stopped halfway, then `Load` still throws `InvalidDataException` (test `Assert_a_broken_file_is_refused`).
- [x] 13. Given a save that succeeds, then `Load` gives the saved state (test `Assert_a_saved_state_is_read_back`).
- [x] 14. Given a folder without a shed file where no save has run, then `Load` gives an empty shed (test `Assert_a_missing_file_is_an_empty_shed`).
