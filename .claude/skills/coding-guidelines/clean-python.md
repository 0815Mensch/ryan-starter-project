# Clean Python

The strict standards for Python: every `.py` file in this repo, such as `tools/local-bridge`. They add to the rules of [SKILL.md](SKILL.md) and [clean-csharp.md](clean-csharp.md), and where they differ, this file wins for Python. Where this file is silent, PEP 8 applies. Someone who knows little Python must be able to follow the code from top to bottom.

- **No tool checks Python here, and none is added.** Check your own diff against each rule before a review; a reviewer reports a break as Important.
- Old code you touch follows them too.

## Setup

### 1. Each project runs with `uv` and its lock
A project folder has a `pyproject.toml`, a `uv.lock` and a `.python-version`. Its code uses nothing newer than the `requires-python` in `pyproject.toml`. Run the tests from the repo root with the lock, so a stale lock fails:
```sh
uv run --directory tools/local-bridge --locked python -m unittest
```

### 2. The standard library first
A new package is its own pull request, with its reason in the description. It goes into `pyproject.toml` with a minimum version (`>=`). `uv lock` writes it into `uv.lock`; commit both with the code that uses it.

## Names

### 3. PEP 8 names, not C# casing
Functions, methods, variables and modules are `snake_case`; classes are `PascalCase`; constants at module level are `UPPER_CASE`. A private name starts with one `_` and is `snake_case` too.
```python
def ProjectFiles(root): ...                  # bad: C# casing
def _projectFiles(root): ...                 # bad: C# casing for a private name
def _project_files(root): ...                # good
TIMEOUT_SECONDS = 600                        # good: a constant at module level
```

### 4. Free short names are few
Free: `i`, `x`, `y`, `id`, and the names of modules. Any other name is spelled out, also in a loop or a lambda: `path`, not `p`.

### 5. A flag is keyword-only
A `bool` parameter stands after `*`, and every call names it.
```python
def search(root, query, paths_only=False): ...      # bad
def search(root, query, *, paths_only=False): ...   # good

search(root, text, True)                            # bad
search(root, text, paths_only=True)                 # good
```

## Size and order

### 6. The C# limits, counted by hand, with two differences
The limits of [clean-csharp.md](clean-csharp.md) rule 5 apply to Python too, and so does the complexity limit of [SKILL.md](SKILL.md). Two differences: a line has at most 120 characters (PEP 8's 79 does not apply), and complexity starts at 1: each `if`, `for`, `while`, `except`, `case`, `and` and `or` adds one.

### 7. Imports first, one per line, then the file reads top to bottom
Standard library, packages, then this project, with a blank line between the groups. No `from x import *` and no unused import. After the imports come the constants, the helpers, the functions that use them, and at the end the script's steps under `if __name__ == "__main__":`.
```python
import os, pathlib, subprocess, httpx     # bad: two groups on one line

import os                                 # good
import pathlib
import subprocess

import httpx
```

## Types

### 8. Every function has type hints, tests too
Hints for the parameters and the result, written as `list[str]`, `dict[str, int]` and `X | None`, never `typing.List` or `Optional`. A test method returns `-> None`.
```python
def read_rows(path, limit=None): ...                               # bad
def read_rows(path: Path, limit: int | None = None) -> list[str]: ...  # good
```

### 9. Fixed fields are a dataclass or a NamedTuple
A tuple of two or more values, or a `dict` with known keys, does not say what each part is. Free: values that stay inside one function, and a JSON body an outside API dictates, such as the Ollama request in `server.py`.
```python
def split_entry(text: str) -> tuple[str, str]: ...    # bad: which part is the name?

@dataclass(frozen=True)                               # good: each field has a name
class Entry:
    name: str
    value: str
```

## Errors and values

### 10. Catch only what you expect, and say why an empty handler is right
Never a bare `except:`, and never an `except` that only passes.
```python
try:                                                  # bad
    text = path.read_text(encoding="utf-8")
except:
    pass

try:                                                  # good
    text = path.read_text(encoding="utf-8")
except FileNotFoundError:
    text = ""  # The file is created on the first run.
```

### 11. Check outside input with `if` and `raise`, never `assert`
`python -O` removes every `assert`.
```python
assert name in known                                  # bad
if name not in known:                                 # good
    raise ValueError(f"No skill {name}. Known: {', '.join(known)}")
```

### 12. No mutable default argument
```python
def attach(files: list[str] = []): ...               # bad: one list shared by every call

def attach(files: list[str] | None = None): ...      # good: None, then a new list inside
```

### 13. Text names its encoding, files close themselves, and a program gets a list
Text from outside may begin with `-`: it goes after `--end-of-options` (git) or `--`, so that it is read as a value, never as an option.
```python
text = open(path).read()                             # bad: the file stays open, and the system picks the encoding
subprocess.run(f"git diff {reviewed}", shell=True)   # bad: text from outside becomes a command
subprocess.run(["git", "diff", reviewed], check=True)  # bad: --output=x is read as an option

text = path.read_text(encoding="utf-8")              # good
subprocess.run(["git", "diff", "--end-of-options", reviewed], check=True)  # good
```

### 14. A function returns its value, and messages go to stderr
A function prints nothing: it returns. A script prints its result to stdout and each message to stderr.
```python
def find_folder(name: str) -> Path:
    print("searching")                               # bad: a message on stdout
    return folder

print(f"{name}: {error}")                            # bad: an error on stdout
print(f"{name}: {error}", file=sys.stderr)           # good
```

### 15. A docstring only where an outside program reads it
An MCP tool's docstring is its description, so it stays. Any other docstring goes. A `#` comment says why, as [SKILL.md](SKILL.md) says for comments.
```python
"""Tests the local model hard."""                    # bad: nothing outside reads it
```

## Tests

### 16. `unittest`, and test names as sentences
A test file is `test_<module>.py`, next to its code. A test method starts with `test_`, which the runner needs, then a sentence in `snake_case` that says what is checked: `test_ask_refuses_without_a_model`, not `Assert_` (that is C#). Only an end-to-end test speaks in the first person: `test_i_quit_and_the_file_is_logged`.

### 17. Test doubles come from `unittest.mock`, and no test calls the network or a model
Patch what is outside the code, as `test_server.py` patches `httpx.post`. A hand-written double is a small class named `Mock...` with only the methods the code calls. The model bench (`bench.py`) is run by hand and is not a test.
