# Clean C#

The strict standards for C# code, tests too. Someone who knows little C# must be able to follow the code from top to bottom.

- **(build)**: `dotnet build` refuses it. Fix the code. Never switch a rule off or raise a limit, unless an outside program dictates the shape: then for that one place, with the reason.
- **(review)**: no tool finds it. Check your own diff against each of these before a review; a reviewer reports a break as Important.
- Old code you touch follows them too.

Partly based on the [Dextinity](https://github.com/vivid-planet/dextinity) coding guidelines (BSD 2-Clause, Vivid Planet Software GmbH), marked with *, in our own words and for C#.

## Names

### 1. A name tells what you get, without opening the method * (review)
It names the job, not how it is done or what it looks like: `SaveQueue`, not `ThreadHelper`. One vague word is not enough: no `Is`, `Same`, `Values`, `Check`, `Handle`, `Process`.
```csharp
if (Library.Is(path) && Same(first, second))                           // bad
if (IsLibraryFolder(path) && HaveSameContent(first, second))           // good
```

### 2. A bool reads as a yes or no question, never as a negative * (review)
It starts with `is`, `has`, `can`, `should` or a verb such as `keeps`.
```csharp
private bool mine;  private bool isNotReady;                           // bad
private bool _wasSetByUs;  private bool _isReady;                      // good
```

### 3. No abbreviations, not even in a lambda * (review)
Free: `i` for an index, `x` and `y`, `id`, and names everyone knows, such as `Json`.
```csharp
orders.Where(o => o.Itms.Count > 0)                                    // bad
orders.Where(order => order.Items.Count > 0)                           // good
```

### 4. A number says its unit (review)
```csharp
private int wait;  long time;                                          // bad
private int _framesUntilRetry;  long elapsedTicks;                     // good
```

## Size and order

### 5. Small methods, files and lines (build)
A method has at most 30 lines between its braces, a file 300 lines of code (empty and comment lines do not count), a line 120 characters. At most 3 `if`, loops or `try` inside each other. Split by meaning, into parts with a clear name, not in the middle.
```csharp
void Import() { /* 80 lines: read, check, convert, save */ }           // bad

void Import(string path)                                               // good
{
    List<Row> rows = ReadRows(path);
    ThrowIfInvalid(rows);
    Save(ConvertToOrders(rows));
}
```

### 6. A list that does not fit on one line has one item per line (review)
```csharp
Save(order, folder,                                                    // bad
    overwrite: true, log);

Save(                                                                  // good
    order,
    folder,
    overwrite: true,
    log);
```

### 7. A file reads from top to bottom (review)
Fields, constructor, public members, then private ones. A helper stands below the method that uses it.
```csharp
private static string Trim(string text) => ...;                        // bad: the detail comes first
public static Order Read(string path) => ...;

public static Order Read(string path) => ...;                          // good
private static string Trim(string text) => ...;
```

## One thing at a time

### 8. An expression does not change anything on the side (build: assignments; review: the rest)
```csharp
Open(header = CreateHeader());                                         // bad (build)
string? error = seen.Add(key) ? null : "listed twice";                 // bad (review): the question also adds

Header header = CreateHeader();                                        // good
Open(header);
bool isListedTwice = !seen.Add(key);
```

### 9. No `? :` inside another `? :` (build)
```csharp
string label = isOpen ? "open" : isLocked ? "locked" : "closed";       // bad

string label = state switch                                            // good
{
    DoorState.Open => "open",
    DoorState.Locked => "locked",
    _ => "closed",
};
```

### 10. A long condition gets names (build: more than 3 `&&`, `||` or `? :`)
```csharp
if (seat is null || seat.IsTaken || seat.IsBroken || seat.Row < FirstRow || seat.Row > LastRow)   // bad

bool isFree = seat is { IsTaken: false, IsBroken: false };                                        // good
bool isInHall = seat is { Row: >= FirstRow and <= LastRow };
if (!isFree || !isInHall)
```

### 11. A chain computes a value, `foreach` does something * (review)
```csharp
old.Append(target).ToList().ForEach(Delete);                           // bad

foreach (string path in old.Append(target))                            // good
{
    Delete(path);
}
```

## Types

### 12. A named type crosses a method's border, not a tuple (review)
This holds for a return value, a parameter, a property and a field. Free: a tuple that stays inside one method body.
```csharp
(string, string?) Resolve(string entered)                              // bad: which text is what?
void Serve(params (string, int)[] dishes)                              // bad: what is the number?

FolderResult FindFolder(string entered)                                // good: one type per outcome
record FolderFound(string Path) : FolderResult;
record FolderMissing(string Problem) : FolderResult;
void Serve(params Portion[] portions)                                  // good: record Portion(string Dish, int Grams)
```

### 13. Text from outside becomes a type once, where it comes in (review)
After that, no code looks inside the text again.
```csharp
if (text.StartsWith("table:")) number = int.Parse(text[6..]);          // bad, in five places

Seat seat = Seat.Parse(text);                                          // good, in one place
if (seat is TableSeat table) { number = table.Number; }
```

### 14. One state is one enum, not several bools or a text (review)
A text that stands for a state and is compared with fixed values is a state too. It is compared only where it comes in (rule 13) and turns into text only where it is written out.
```csharp
bool isRunning;  bool hasFailed;  bool isClosed;                       // bad: running and closed at once?
if (size == "large")                                                   // bad: "big" builds too
enum PrinterState { Waiting, Running, Failed, Closed }                 // good
if (size == Size.Large)                                                // good
```

### 15. Never `!` to silence a null warning * (review)
Handle the null, or make it impossible.
```csharp
printer!.Start();                                                      // bad: crashes without a reason

Printer printer = _printer                                             // good
    ?? throw new InvalidOperationException("Load runs before Start.");
```

### 16. Neighbours of the same type are named in the call * (review)
```csharp
new Area(16, 24, 320, 180)                                             // bad: what is 24?
new Area(left: 16, top: 24, width: 320, height: 180)                   // good
```

## Errors

### 17. An exception is for the unexpected, not for a normal answer * (review)
```csharp
try { number = int.Parse(text); }                                      // bad
catch (FormatException) { number = 0; }

if (!int.TryParse(text, out int number)) { return NoNumber; }          // good
```

### 18. No empty `catch` (build)
Do something, or say in it why nothing is right.
```csharp
catch (IOException) { }                                                // bad

catch (IOException)                                                    // good
{
    // Only a leftover temporary file: the next start deletes it.
}
```

## Nothing double, nothing left over

### 19. The same lines a second time get one home (review)
```csharp
void OnOpen()  { try { shop.Open(); }  catch (Exception e) { Stop(e); } }   // bad: the same try seven times
void OnClose() { try { shop.Close(); } catch (Exception e) { Stop(e); } }

void OnOpen()  => RunOrStop(shop.Open);                                // good
void OnClose() => RunOrStop(shop.Close);
```

### 20. No leftovers * (build)
No unused `using`, private method, its parameter, or local variable, no commented-out code, no `TODO`: writing-code-well says where an idea for later goes.
```csharp
// TODO: faster                                                        // bad
// Order old = Load(path);
Order order = Read(path);

Order order = Read(path);                                              // good
```

### 21. A comment stands on the line it explains and never names a ticket or pull request * (review)
If one may stay at all, see "Comments" in [SKILL.md](SKILL.md). Whoever changes the code changes its comment too.
```csharp
// ABC-12: the timeout is needed                                       // bad
Client client = new Client(address, retries: 3, timeoutSeconds: 60);

Client client = new Client(                                            // good
    address,
    retries: 3,
    timeoutSeconds: 60); // The first answer after a restart takes 50 seconds.
```

## Tests

### 22. A test reads like a story (review)
Test data says what it stands for and fits the theme of the project, such as dishes for a restaurant: no `"b"` or `"c"`. No small language inside a text that the reader has to learn first: each step is a call with a name. Free: the input in a test of the code that reads that text.
```csharp
visit.Run("b c table:2 pay");                                          // bad: what is this?

visit.Order("Soup");                                                   // good
visit.Order("Apple pie");
visit.MoveToTable(number: 2);
visit.Pay();
```

## Loose types and waiting

### 23. Never `object` or `dynamic` where the type is known * (review)
The compiler then finds a wrong value, not the user. Free: where .NET asks for it, such as `Equals(object? other)`.
```csharp
record Change(string Name, object Value);                              // bad: anything fits in

record DarkModeChanged(bool IsOn) : Change;                            // good: one type per kind
record LanguageChanged(Language Language) : Change;
```

### 24. Inside `using` or `try`, wait for the result before you return it * (build: `using`; review: `try`)
Otherwise the file is closed too early, or the `catch` never sees the error.
```csharp
using StreamReader reader = new StreamReader(path);
return reader.ReadToEndAsync();                                        // bad: closed while still reading

using StreamReader reader = new StreamReader(path);
return await reader.ReadToEndAsync();                                  // good
```

### 25. A variable is declared with its type (build; patterns: review)
`var` stands only where no type name can take its place: an anonymous type, or a pattern that must also match null.
```csharp
var order = Read(path);                                                // bad: what comes back?
Order order = Read(path);                                              // good

var prices = menu.Select(dish => new { dish.Name, dish.Price });       // good: this type has no name
if (order is { Note: var note })                                       // good: the note may be null
```

## Test values, constructors and parameters

### 26. A test value has a name, never a bare row of `true` and `false` (review)
Attribute rows such as `[InlineData]` too.
```csharp
[InlineData(true, false)]                                              // bad: what is off here?

[InlineData(Door.Open, Light.Off)]                                     // good: enum Door, enum Light
```

### 27. A constructor does no side work, the caller does it (review)
It only takes what it gets. Creating a folder or writing a file happens before, where the reader sees it. Free: the constructor of a test class, which is the test's setup.
```csharp
public OrderStore(string folder)                                       // bad: `new` writes to the disk
{
    Directory.CreateDirectory(folder);
    _folder = folder;
}

Directory.CreateDirectory(folder);                                     // good: the caller does it,
OrderStore store = new OrderStore(folder);                             // the constructor only keeps the path
```

### 28. A parameter keeps the value it came with (review)
A changed value gets its own local with its own name. Free: `ref` and `out`, which are there to be changed.
```csharp
guest = guest.Trim();                                                  // bad: the parameter guest now means two things

string trimmedGuest = guest.Trim();                                    // good
```

### 29. A script tool that compiles more files carries their hash (review; `SharedCodeHashTests` in the check keeps it)
`dotnet run tool.cs` rebuilds only when the entry file itself changed, so changed shared code in another file runs an old build unnoticed. So a tool with `#:property UsesSharedTools=true` carries `#:property SharedHash=<hash>` of the shared folder in its entry file, and a test keeps it current: `tools/pr-status/PrStatus.cs` and `tools/check-open-prs/CheckOpenPrs.cs` do it for `tools/shared`. When the shared code changes, the test names the line to write, and the check fails until it is written.
```csharp
#:property SharedHash=<hash>                                           // good: the entry file's hash of tools/shared
```
