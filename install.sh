#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$(readlink -f "$0")")"
export DOTNET_NOLOGO=1 DOTNET_CLI_TELEMETRY_OPTOUT=1
uv_version=0.11.32
system_programs=/usr/local/bin:/usr/bin

die() { echo "install.sh: $*" >&2; exit 1; }

has_sdk() {
    local sdks
    sdks=$(dotnet --list-sdks 2>/dev/null) || return 1
    grep -q '^10\.0\.' <<<"$sdks"
}

run_as_root() {
    local as_root=()
    if ((EUID != 0)); then
        sudo --non-interactive true 2>/dev/null || die "run as root or with password-free sudo to run: $*"
        as_root=(sudo --non-interactive --set-home)
    fi
    "${as_root[@]}" "$@"
}

apt_install() {
    command -v apt-get >/dev/null || die "apt-get not found; install yourself: $*"
    local apt=(env DEBIAN_FRONTEND=noninteractive apt-get -o DPkg::Lock::Timeout=300)
    run_as_root "${apt[@]}" update
    run_as_root "${apt[@]}" install -y --no-install-recommends "$@"
}

# Not a pipx in the user's home: run as root, it would leave files there that belong to root.
find_pipx() { PATH=$system_programs command -v pipx; }

# /opt and /usr/local/bin, so that every user can run it.
install_uv() {
    local pipx
    find_pipx >/dev/null || apt_install ca-certificates pipx
    pipx=$(find_pipx)
    run_as_root env PIPX_HOME=/opt/pipx PIPX_BIN_DIR=/usr/local/bin "$pipx" install "uv==$uv_version" </dev/null
}

packages=()
command -v git >/dev/null || packages+=(git)
command -v curl >/dev/null || packages+=(curl)
command -v xz >/dev/null || packages+=(xz-utils)
has_sdk || packages+=(dotnet-sdk-10.0)
((${#packages[@]} == 0)) || apt_install ca-certificates "${packages[@]}"
has_sdk || die "dotnet still shows no 10.0 SDK; another dotnet comes first on the PATH: $(command -v dotnet)"
command -v uv >/dev/null || install_uv
command -v uv >/dev/null || die "uv is installed, but /usr/local/bin is not on the PATH"
dotnet restore </dev/null
if git rev-parse --git-dir >/dev/null 2>&1; then sh .githooks/install; fi
echo "install.sh: ready"
