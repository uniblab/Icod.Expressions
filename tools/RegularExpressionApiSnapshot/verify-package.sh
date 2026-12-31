#!/bin/sh
set -eu
if [ "$#" -ne 1 ] || [ ! -f "$1" ]; then
    echo 'Expected one candidate .nupkg from the repository root.' >&2
    exit 2
fi

work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT HUP INT TERM
configuration=${BUILD_CONFIGURATION:-Staging}
project=tools/RegularExpressionApiSnapshot
dotnet build "$project" -c "$configuration"
for framework in net8.0 net9.0 net10.0; do
    echo "Checking the packaged $framework public API"
    dotnet run --project "$project" -c "$configuration" --no-build --no-restore -- \
        --package "$1" "$framework" --verify-xml > "$work/$framework.txt"
    # The reviewed snapshot includes the assembly version used by compiled clients.
    diff -u doc/Icod.Expressions-Public-API.txt "$work/$framework.txt"
    pwsh -NoProfile -File packaging/VerifyPublicApi.ps1 -SnapshotPath "$work/$framework.txt"
done
