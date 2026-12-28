# Docs wiki

## Description
`docs/README.md` is the home of a wiki with topic pages in `docs/wiki/`. It links the documents with a short summary each, without copying them. The writing-code-well skill says to add new documents to it. Checked files are all `.md` files, `.claude/skills` included, except files that git ignores (criterion 6), and except those in folders inside the repo named `.git`, `bin`, `obj` or `work`, in any other checkout inside the repo, such as a worktree, or in a Python environment (criterion 5).

## Acceptance criteria
- [x] 1. Given the root README, then it links `docs/README.md`, and that page links every page in `docs/wiki/`; otherwise `dotnet test` fails.
- [x] 2. Given a page in `docs/wiki/`, then it links back to `docs/README.md`; otherwise `dotnet test` fails.
- [x] 3. Given a relative link in a checked `.md` file to a file or folder that is missing, or written in another case, when `dotnet test` runs, then it fails and names file and link. For `file.md#part` the file is checked. `%20` is decoded and a leading `/` means the repo root. Web links, links to `#` parts of the same page and links inside code are ignored.
- [x] 4. Given a checked `.md` file that neither `docs/README.md` nor a page in `docs/wiki/` links, when `dotnet test` runs, then it fails and names the file.
- [x] 5. Given a folder inside the repo with a `pyvenv.cfg` file, such as the Python environment `tools/local-bridge/.venv`, when `dotnet test` runs, then the `.md` files in it are not checked: their links are not read and they need no link.
- [x] 6. Given a `.md` file that git ignores, such as the bench report `tools/local-bridge/bench-report-<model>.md`, when `dotnet test` runs, then it is not checked: its links are not read and it needs no link. A file git does not ignore, a tracked one included, is checked as before. A link from a checked file to an ignored file is checked on disk as criterion 3 says, so it fails in CI, where that file is absent. If git cannot answer in a git repository, the test fails.
