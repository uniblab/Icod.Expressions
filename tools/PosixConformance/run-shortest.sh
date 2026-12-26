#!/bin/sh
set -eu
cd "$(dirname "$0")/../.."
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT HUP INT TERM
configuration=${BUILD_CONFIGURATION:-Staging}
cc -std=c11 -Wall -Wextra -Werror tools/PosixConformance/shortest-oracle.c -o "$work/shortest-oracle"
dotnet run --project tools/PosixConformance/PosixConformance.csproj \
    -c "$configuration" -- --shortest-oracle "$work/shortest-oracle"
sh tools/PosixConformance/run-capture-results.sh
