## Story
As a keeper of the tool library, I want a save that is cut off not to destroy the shed file, so that I do not lose the loans.

## In scope
- `ShedStore.Save` keeps the last complete state readable when writing stops halfway: the `writeAllBytes` given to the store has written only part of the bytes and throws
- A save writes file content only through that `writeAllBytes`; copying a file counts as writing
- The state stays readable also if the program ends the moment the writing stops, so nothing that `Save` does after the failure may be needed for it
- All files a save needs lie in the folder of the shed file, and the state stays readable if that folder is moved

## Out of scope
- Two saves at the same time
- Repairing a shed file that is already broken
- Changing what is saved, or how a `ShedStore` is created: its constructors stay

## Acceptance criteria
- [ ] Given a saved shed, when writing stops halfway through the first write of the next save, then `Load` gives the state saved before.
- [ ] Given no save has succeeded yet, when writing stops halfway through the first write of the first save, then `Load` gives an empty shed.
- [ ] Given writing stops halfway at any write of a save, then `Save` passes the exception on and `Load` gives a complete state: the one before the save (an empty shed if there was none) or the new one.
- [ ] Given a save stopped halfway, when the next save succeeds, then `Load` gives its state.
- [ ] Given a save succeeds, then the folder of the shed file holds the shed file and nothing else, also after a save before it that stopped halfway, whether the program went on or ended there.
- [ ] Given a shed file that is broken although no save stopped halfway, then `Load` still throws `InvalidDataException`.
