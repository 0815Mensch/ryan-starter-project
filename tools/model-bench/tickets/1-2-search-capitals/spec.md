# Search whatever the capitals

## Description
Today the search of the tool catalogue finds a tool only when the searched text is written with the same capitals as the tool's name: "Drill" finds "Cordless Drill", "drill" does not. A member should not have to guess how a name is written. So the search ignores the difference between capital and small letters, in the searched text and in the name.

## Scope
In scope:
- Searching the tool catalogue by a part of a name.

Out of scope:
- Spelling mistakes and other languages.
- The order of the results.
- Searching members or loans.
- Anything else about how the searched text is matched, such as an empty text or spaces around it: it stays as it is.

Assumptions:
- Capital and small letters are the letters A to Z and a to z. How other letters compare is not specified, as other languages are out of scope.
- The result is the same on every computer, whatever its language settings.

Open decisions: none.

## Acceptance criteria
- [ ] 1. Given a tool named "Cordless Drill", when the search is for "drill", then the tool is found.
- [ ] 2. Given a tool named "Cordless Drill", when the search is for "dRILL", then the tool is found.
- [ ] 3. Given no tool name contains the searched text, in whatever capitals, when the search runs, then the result is empty. Example: the tools "Cordless Drill" and "Folding Ladder", and a search for "saw".

Still as before:
- [ ] 4. Given the tools "Cordless Drill" and "Folding Ladder", when the search is for "Drill", then the result is only "Cordless Drill" (existing test `Assert_a_part_of_the_name_is_found`).

On every computer:
- [ ] 5. Given a computer with Turkish language settings and a tool named "Cordless Drill", when the search is for "dRILL", then the tool is found.
