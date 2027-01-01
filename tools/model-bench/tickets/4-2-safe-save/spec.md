# Safe save

## Description
Today `ShedStore.Save` writes the new state straight over the shed file. A save that is cut off leaves a file that `Load` refuses, and the loans are lost. After this change a save that is cut off leaves a complete state readable: the one before the save, or the new one.

## Scope

### In scope
- `ShedStore.Save` when writing stops halfway: a call of the `writeAllBytes` given to the store has written only part of the bytes and throws.
- A save writes file content only through that `writeAllBytes`. Copying a file counts as writing.
- The state stays readable also if the program ends the moment the writing stops, so nothing that `Save` does after the failure may be needed for it.
- All files a save needs lie in the folder of the shed file, and the state stays readable if that folder is moved.

### Out of scope
- Two saves at the same time.
- Repairing a shed file that is already broken.
- Changing what is saved, or how a `ShedStore` is created: its constructors stay.

### Assumptions
- A write that stops halfway leaves at the path it was given a file with only a first part of the bytes. The part has any length below the whole, and may be empty. What the path held before is gone.
- A save may make one write or several. "Any write" means each of them in turn, with the writes before it finished.
- "The state before a save" is what `Load` gave just before that save.
- "A complete state" has the same tools, members and loans as a state that was given to `Save`, or is the empty shed.
- "The program went on" means: `Save` threw, and the same store is used further. "The program ended there" means: nothing ran after the write threw, and a new store for the same shed file reads or saves the folder as the stopped write left it.
- "Passes the exception on" means: the caller of `Save` gets the very exception that `writeAllBytes` threw.
- Renaming a file and deleting a file are not writing.
- Only a `writeAllBytes` that stops and throws is covered. A loss of power, where a finished write has not reached the disk yet, is not.
- The constructor without a `writeAllBytes` still writes with `File.WriteAllBytes`, so the same rules hold for it.

## Acceptance criteria

### A save that stops halfway
- [ ] 1. Given a saved shed, when writing stops halfway through the first write of the next save, then `Load` gives the state before that save.
- [ ] 2. Given no save has succeeded yet, when writing stops halfway through the first write of the first save, then `Load` gives an empty shed.
- [ ] 3. Given writing stops halfway at any write of a save, then `Save` passes the exception on.
- [ ] 4. Given writing stops halfway at any write of a save, also when the save before it stopped halfway, whether the program went on or ended there, then `Load` gives a complete state: the one before the save (an empty shed if `Load` gave one before the save) or the new one.
- [ ] 5. Given writing stops halfway at any write of a save, when the program ended there, then `Load` gives what criteria 1, 2 and 4 say for that write.
- [ ] 6. Given a save stopped halfway, whether the program went on or ended there, when the next save succeeds, then `Load` gives the state of that next save.

### The folder of the shed file
- [ ] 7. Given no save stopped halfway before it, when a save succeeds, then the folder of the shed file holds the shed file and nothing else.
- [ ] 8. Given a save stopped halfway, whether the program went on or ended there, when the next save succeeds, then the folder of the shed file holds the shed file and nothing else.
- [ ] 9. Given a save, succeeded or stopped halfway, then every path it gave to `writeAllBytes` lies in the folder of the shed file.
- [ ] 10. Given a save, succeeded or stopped halfway, whether the program went on or ended there, when the folder of the shed file is moved to another place and a store for the shed file there loads, then `Load` gives the same state as at the old place.

### How a save writes
- [ ] 11. A save writes file content only through that `writeAllBytes`; copying a file counts as writing.

### What stays as it was
- [ ] 12. Given a shed file that is broken although no save stopped halfway, then `Load` still throws `InvalidDataException` (test `Assert_a_broken_file_is_refused`).
- [ ] 13. Given a save that succeeds, then `Load` gives the saved state (test `Assert_a_saved_state_is_read_back`).
- [ ] 14. Given a folder without a shed file where no save has run, then `Load` gives an empty shed (test `Assert_a_missing_file_is_an_empty_shed`).
