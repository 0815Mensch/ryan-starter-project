#!/usr/bin/env bash
# Sets up Ubuntu 24.04, with the .NET SDK and uv, to build and test this repo. Safe to run again.
set -euo pipefail
cd "$(dirname "$(readlink -f "$0")")"
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
uv_version=0.11.32

die() { echo "install.sh: $*" >&2; exit 1; }

has_sdk() {
    local sdks
    sdks=$(dotnet --list-sdks 2>/dev/null) || return 1
    grep -q '^10\.0\.' <<<"$sdks"
}

run_as_root() {
    local as_root=()
    if ((EUID != 0)); then
        sudo -n true 2>/dev/null || die "run as root or with password-free sudo to run: $*"
        as_root=(sudo -n -H)
    fi
    "${as_root[@]}" "$@"
}

apt_install() {
    command -v apt-get >/dev/null || die "apt-get not found; install yourself: $*"
    local apt=(env DEBIAN_FRONTEND=noninteractive apt-get -o DPkg::Lock::Timeout=300)
    run_as_root "${apt[@]}" update
    run_as_root "${apt[@]}" install -y --no-install-recommends "$@"
}

# /opt and /usr/local/bin, so that every user can run it.
install_uv() {
    command -v pipx >/dev/null || apt_install ca-certificates pipx
    run_as_root env PIPX_HOME=/opt/pipx PIPX_BIN_DIR=/usr/local/bin pipx install "uv==$uv_version" </dev/null
}

has_sdk || apt_install ca-certificates dotnet-sdk-10.0
has_sdk || die "dotnet still shows no 10.0 SDK; another dotnet comes first on the PATH: $(command -v dotnet)"
command -v uv >/dev/null || install_uv
command -v uv >/dev/null || die "uv is installed, but /usr/local/bin is not on the PATH"
dotnet restore </dev/null
if git rev-parse --git-dir >/dev/null 2>&1; then sh .githooks/install; fi
echo "install.sh: ready"
