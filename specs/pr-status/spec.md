# pr-status

## Description
A session spends many calls to learn the state of the open pull requests. One script prints it, one line each.

## Scope
In: `dotnet run tools/pr-status/PrStatus.cs`, run inside a clone; reads GitHub with `gh api` for the repository of `origin`.
Out: changing anything, watching or polling.
Assumption: "comments" are the pull request's conversation comments (where the repo posts the review table and the proof).

## Acceptance criteria
- [ ] 1. Given open pull requests, then one line each: number, "draft" if it is one, mergeable (yes, no, unknown), checks on the last commit (passed, failed, running, none), review (yes, old, no), proof (yes, old, no), title.
- [ ] 2. A proof comment contains "Proof of testing". A review comment contains the word "review" and a table whose first column is headed "Criterion", "#" or "number". Upper or lower case does not matter. One comment can be both. Each is "yes" when such a comment names the last commit (its first 7 characters), "old" when there is one but none names it, else "no".
- [ ] 3. Only comments by the owner, a member or a collaborator count: anyone can comment on a public repository.
- [ ] 4. A title is printed without control characters and cut at 80 characters.
- [ ] 5. With no open pull request it says so. When `gh` or `git` fails, it prints one line with the reason and exits with 1.
- [ ] 6. The reviewing-work skill says to use it, and that after a clean fix pass the review table comment is posted again, naming the new commit.

## Design
One file-based C# app with `#:property PublishAot=false`, so its lock file holds no SDK-bound packages. Every list is read page by page (per_page=100) until a short page. Tests start the script with a stand-in `gh` on PATH (a shell script, so these tests are skipped on Windows) and a temporary git repository.

## Slices
1. Script, tests, skill line - tests: 1-5
