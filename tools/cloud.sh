#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")/.."
export DOTNET_ROOT=/workspace/.dotnet
export PATH="$DOTNET_ROOT:$PATH"
export DOTNET_CLI_HOME=/workspace/scratch/cli DOTNET_GENERATE_ASPNET_CERTIFICATE=false
export NUGET_PACKAGES=/workspace/scratch/nuget DOTNET_TieredCompilation=0 DOTNET_CLI_TELEMETRY_OPTOUT=1
# The .NET 8 SDK's Git reader rejects cloud worktrees with extensions.objectFormat.
# The benchmark does not need Source Link metadata.
dotnet build tools/Bench -c Release --disable-build-servers -p:EnableSourceControlManagerQueries=false
dotnet tools/Bench/bin/Release/net8.0/Bench.dll "$@"
