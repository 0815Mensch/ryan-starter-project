# Search whatever the capitals

## Description
The search of the tool catalogue finds tools by a part of their name. It used to find a tool only when the searched text was written with the same capitals as the name, so a member had to guess how a name is written. Now the search ignores the difference between capital and small letters (A to Z), in the searched text and in the name: "drill" and "dRILL" both find "Cordless Drill".

## Acceptance criteria

### Whatever the capitals
- [x] 1. Given a tool named "Cordless Drill", when the search is for "drill", then the tool is found.
- [x] 2. Given a tool named "Cordless Drill", when the search is for "dRILL", then the tool is found.
- [x] 3. Given no tool name contains the searched text, in whatever capitals, when the search runs, then the result is empty. Example: the tools "Cordless Drill" and "Folding Ladder", and a search for "saw".
- [x] 5. Given the searched text and a part of a tool's name differ only in capital and small letters from A to Z, when the search runs, then the tool is found.

### Still as before
- [x] 4. Given the tools "Cordless Drill" and "Folding Ladder", when the search is for "Drill", then the result is only "Cordless Drill" (existing test `Assert_a_part_of_the_name_is_found`).
