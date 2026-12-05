#!/usr/bin/env bash
set -euo pipefail

repo_dir="$(cd -- "$(dirname -- "${BASH_SOURCE[0]}")/.." && pwd)"
cd "$repo_dir"

if command -v dotnet >/dev/null 2>&1; then
    exec dotnet "$@"
fi

for tool_root in "$repo_dir/.tools" "$repo_dir/../.tools" "$HOME/.dotnet"; do
    sdk="$tool_root/dotnet/dotnet"
    if [[ "$tool_root" == "$HOME/.dotnet" ]]; then
        sdk="$tool_root/dotnet"
    fi
    if [[ -x "$sdk" ]]; then
        export DOTNET_CLI_HOME="${DOTNET_CLI_HOME:-$tool_root/dotnet-home}"
        export DOTNET_CLI_TELEMETRY_OPTOUT="${DOTNET_CLI_TELEMETRY_OPTOUT:-1}"
        export NUGET_PACKAGES="${NUGET_PACKAGES:-$tool_root/nuget/packages}"
        exec "$sdk" "$@"
    fi
done

echo "Установите .NET SDK из global.json: https://dotnet.microsoft.com/download/dotnet/10.0" >&2
exit 1
