#!/usr/bin/env bash
# Sets up Ubuntu 24.04 to build and test this repo. Safe to run again.
set -euo pipefail
cd "$(dirname "$(readlink -f "$0")")"
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1

die() { echo "install.sh: $*" >&2; exit 1; }

has_sdk() {
    local sdks
    sdks=$(dotnet --list-sdks 2>/dev/null) || return 1
    grep -q '^10\.0\.' <<<"$sdks"
}

apt_install() {
    command -v apt-get >/dev/null || die "apt-get not found; install the .NET 10 SDK yourself"
    local as_root=()
    if ((EUID != 0)); then
        sudo -n true 2>/dev/null || die "run as root or with password-free sudo to install: $*"
        as_root=(sudo -n)
    fi
    local apt=("${as_root[@]}" env DEBIAN_FRONTEND=noninteractive apt-get -o DPkg::Lock::Timeout=300)
    "${apt[@]}" update
    "${apt[@]}" install -y --no-install-recommends "$@"
}

has_sdk || apt_install ca-certificates dotnet-sdk-10.0
has_sdk || die "dotnet still shows no 10.0 SDK; another dotnet comes first on the PATH: $(command -v dotnet)"
dotnet restore </dev/null
if git rev-parse --git-dir >/dev/null 2>&1; then sh .githooks/install; fi
echo "install.sh: ready"
