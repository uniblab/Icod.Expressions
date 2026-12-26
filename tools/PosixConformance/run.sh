#!/bin/sh
set -eu
cd "$(dirname "$0")/../.."
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT HUP INT TERM
configuration=${BUILD_CONFIGURATION:-Staging}
cc -std=c11 -Wall -Wextra -Werror tools/PosixConformance/oracle.c -o "$work/posix-anchor-oracle"
dotnet run --project tools/PosixConformance/PosixConformance.csproj \
    -c "$configuration" -- --oracle "$work/posix-anchor-oracle"
sh tools/PosixConformance/run-capture-results.sh
