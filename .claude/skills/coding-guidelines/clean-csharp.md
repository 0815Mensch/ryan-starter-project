# Clean C#

The strict standards for C# code, tests too. Someone who knows little C# must be able to follow the code from top to bottom.

- **(build)**: `dotnet build` refuses it. Fix the code. Never switch a rule off or raise a limit, unless an outside program dictates the shape: then for that one place, with the reason.
- **(test)**: a test in the check refuses it; the rule names the test.
- **(review)**: no tool finds it. Check your own diff against each of these before a review; a reviewer reports a break as Important.
- Old code you touch follows them too.

Rules marked * are partly based on the [Dextinity](https://github.com/vivid-planet/dextinity) coding guidelines (BSD 2-Clause, Vivid Planet Software GmbH), in our own words and for C#.

## Names

### 1. A name tells what you get, without opening the method * (review)
It names the job, not how it is done or what it looks like: `SaveQueue`, not `ThreadHelper`. One vague word is not enough: no `Is`, `Same`, `Values`, `Check`, `Handle`, `Process`. Good: `IsLibraryFolder(path)`, `HaveSameContent(first, second)`.

### 2. A bool reads as a yes or no question, never as a negative * (review)
It starts with `is`, `has`, `can`, `should` or a verb such as `keeps`: `_wasSetByUs`, `_isReady`, not `mine`, `isNotReady`.

### 3. No abbreviations, not even in a lambda * (review)
Free: `i` for an index, `x` and `y`, `id`, and names everyone knows, such as `Json`. Bad: `o => o.Itms.Count`.

### 4. A number says its unit (review)
`_framesUntilRetry`, `elapsedTicks`, not `wait`, `time`.

## Size and order

### 5. Small methods, files and lines (build)
A method has at most 30 lines between its braces, a file 300 lines of code (empty and comment lines do not count), a line 120 characters, and at most 3 `if`, loops or `try` inside each other; split by meaning, into parts with a clear name, not in the middle.

### 6. A list that does not fit on one line has one item per line (review)
```csharp
Save(
    order,
    folder,
    overwrite: true,
    log);
```

### 7. A file reads from top to bottom (review)
Fields, constructor, public members, then private ones. A helper stands below the method that uses it.

## One thing at a time

### 8. An expression does not change anything on the side (build: assignments; review: the rest)
```csharp
Open(header = CreateHeader());                                         // bad (build)
string? error = seen.Add(key) ? null : "listed twice";                 // bad (review): the question also adds
bool isListedTwice = !seen.Add(key);                                   // good
```

### 9. No `? :` inside another `? :` (build)
Use a `switch` expression instead.

### 10. A long condition gets names (build: more than 3 `&&`, `||` or `? :`)
Name the parts of the condition in variables.

### 11. A chain computes a value, `foreach` does something * (review)
Bad: `old.Append(target).ToList().ForEach(Delete);`

## Types

### 12. A named type crosses a method's border, not a tuple (review)
This holds for a return value, a parameter, a property and a field. Free: a tuple that stays inside one method body.
```csharp
(string, string?) Resolve(string entered)                              // bad: which text is what?
FolderResult FindFolder(string entered)                                // good: one type per outcome
record FolderFound(string Path) : FolderResult;
record FolderMissing(string Problem) : FolderResult;
```

### 13. Text from outside becomes a type once, where it comes in (review)
After that, no code looks inside the text again: `Seat.Parse(text)` once, not `text.StartsWith("table:")` in many places.

### 14. One state is one enum, not several bools or a text (review)
A text that stands for a state and is compared with fixed values is a state too. It is compared only where it comes in (rule 13) and turns into text only where it is written out.
```csharp
bool isRunning;  bool hasFailed;  bool isClosed;                       // bad: running and closed at once?
enum PrinterState { Waiting, Running, Failed, Closed }                 // good
```

### 15. Never `!` to silence a null warning * (review)
Handle the null, or make it impossible: `_printer ?? throw new InvalidOperationException("Load runs before Start.")`.

### 16. Neighbours of the same type are named in the call * (review)
`new Area(left: 16, top: 24, width: 320, height: 180)`

## Errors

### 17. An exception is for the unexpected, not for a normal answer * (review)
`int.TryParse`, not `int.Parse` in a `try` that catches `FormatException`.

### 18. No empty `catch` (build)
Do something in it, or say in a comment why nothing is right.

## Nothing double, nothing left over

### 19. The same lines a second time get one home (review)
The same `try` around several calls becomes one `RunOrStop(shop.Open)`.

### 20. No leftovers * (build)
No unused `using`, private method, its parameter, or local variable, no commented-out code, no `TODO`: writing-code-well says where an idea for later goes.

### 21. A comment stands on the line it explains and never names a ticket or pull request * (review)
If one may stay at all, see "Comments" in [SKILL.md](SKILL.md). Whoever changes the code changes its comment too.
```csharp
timeoutSeconds: 60); // The first answer after a restart takes 50 seconds.
```

## Tests

### 22. A test reads like a story (review)
Test data says what it stands for and fits the theme of the project, such as dishes for a restaurant: no `"b"` or `"c"`. No small language inside a text that the reader has to learn first: each step is a call with a name, such as `visit.MoveToTable(number: 2)`, not `visit.Run("b c table:2 pay")`. Free: the input in a test of the code that reads that text.

## Loose types and waiting

### 23. Never `object` or `dynamic` where the type is known * (review)
The compiler then finds a wrong value, not the user: one record type per kind, such as `DarkModeChanged(bool IsOn) : Change`. Free: where .NET asks for it, such as `Equals(object? other)`.

### 24. Inside `using` or `try`, wait for the result before you return it * (build: `using`; review: `try`)
`return await reader.ReadToEndAsync();`: without `await` the file is closed too early, or the `catch` never sees the error.

### 25. A variable is declared with its type (build; patterns: review)
`var` stands only where no type name can take its place: an anonymous type, or a pattern that must also match null. So `{ Total: int total }`, but `{ Note: var note }` where the note may be null.

## Test values, constructors and parameters

### 26. A test value has a name, never a bare row of `true` and `false` (review)
Attribute rows such as `[InlineData]` too: `[InlineData(Door.Open, Light.Off)]`.

### 27. A constructor does no side work, the caller does it (review)
It only takes what it gets. Creating a folder or writing a file happens before, where the reader sees it. Free: the constructor of a test class, which is the test's setup.

### 28. A parameter keeps the value it came with (review)
A changed value gets its own local with its own name, such as `trimmedGuest`. Free: `ref` and `out`, which are there to be changed.

### 29. A script tool that compiles more files carries their hash (test: SharedCodeHashTests)
A tool with `#:property UsesSharedTools=true` carries `#:property SharedHash=<hash>` of `tools/shared` in its entry file; a tool whose folder has more than one `.cs` file also carries `#:property ToolHash=<hash>` of its other files. A changed hash makes `dotnet run` rebuild.
