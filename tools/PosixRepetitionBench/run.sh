#!/bin/sh
set -eu

if [ "$#" -ne 1 ] || [ -d "$1" ]; then
    echo 'Usage: sh tools/PosixRepetitionBench/run.sh output.csv' >&2
    exit 2
fi
output=$1
project=$(CDPATH= cd -- "$(dirname "$0")" && pwd)
work=$(mktemp -d "$(dirname "$output")/.posix-repetition-bench.XXXXXX")
trap 'rm -rf "$work"' EXIT
trap 'exit 1' HUP INT TERM

dotnet build "$project/PosixRepetitionBench.csproj" -c Release -m:1 >&2
for framework in net8.0 net9.0 net10.0; do
    dotnet "$project/bin/Release/$framework/PosixRepetitionBench.dll" > "$work/$framework.csv"
done

awk 'FNR > 1 || NR == 1' "$work/net8.0.csv" "$work/net9.0.csv" "$work/net10.0.csv" > "$work/combined.csv"
mv "$work/combined.csv" "$output"
