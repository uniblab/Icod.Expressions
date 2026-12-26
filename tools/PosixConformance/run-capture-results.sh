#!/bin/sh
set -eu
cd "$(dirname "$0")/../.."
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT HUP INT TERM
configuration=${BUILD_CONFIGURATION:-Staging}
cc -std=c11 -Wall -Wextra -Werror tools/PosixConformance/capture-results-oracle.c -o "$work/capture-results-oracle"
dotnet run --project tools/PosixConformance/PosixConformance.csproj \
    -c "$configuration" -- --capture-results-oracle "$work/capture-results-oracle"
