#!/bin/sh
set -eu
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
sh .githooks/test-coordinating-subagents.sh
dotnet restore --locked-mode -v q tests/Starter.Tests
dotnet test -c Release --no-restore --no-progress --no-ansi --project tests/Starter.Tests
