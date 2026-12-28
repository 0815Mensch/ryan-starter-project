# Install script

## Description
A fresh Linux machine lacks what the repo needs to build and test. `install.sh` at the repo root sets it up in one call, also as the setup script of a cloud environment.

## Acceptance criteria
- [ ] 1. Given a fresh Ubuntu 24.04 as root, when `install.sh` runs, then it exits 0, and `sh .githooks/check` passes afterwards.
- [ ] 2. Given a fresh Ubuntu 24.04 as a normal user with password-free `sudo`, the same holds, and no file in the checkout or the user's home belongs to root.
- [x] 3. Given a finished run, when it runs again, then it exits 0 without calling `apt-get` or `sudo`.
- [x] 4. Given it is called from another folder, such as the parent of the checkout, then it works the same.
- [x] 5. Given something it needs cannot be installed (no `apt-get`, no `sudo` rights, a failed download), or `dotnet` still shows no 10.0 SDK afterwards, then it exits non-zero with a message and never waits for input.
- [x] 6. Given a machine without `uv`, when `install.sh` runs, then a fixed version of `uv` is on the PATH of every user
  afterwards.
