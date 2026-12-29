#!/bin/sh
set -eu
if test "$#" -ne 2; then
    echo 'Usage: run.sh PINNED_GLIBC_CHECKOUT OUTPUT_DIRECTORY' >&2
    exit 2
fi
source_root=$(CDPATH= cd -- "$1" && pwd)
mkdir -p "$2"
output=$(CDPATH= cd -- "$2" && pwd)
root=$(CDPATH= cd -- "$(dirname "$0")/../.." && pwd)
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT HUP INT TERM
cd "$root"
dotnet build tools/LocaleInventory/LocaleInventory.csproj -c Release -m:1 -p:UseSharedCompilation=false
dotnet tools/LocaleInventory/bin/Release/net10.0/LocaleInventory.dll sources "$source_root" "$work/audit"
cmp "$work/audit/source-inventory.json" tools/LocaleInventory/reference/source-inventory.json
# The C.UTF-8 source is an additional root; its imports are already in the
# inventory's conservative closure. No host locale or generator is used.
test "$(git -C "$source_root" hash-object localedata/locales/C)" = fc0614e551519c6b162379bf672b428dba21c12a
mkdir "$work/locales" "$work/input"
revision=74f59e9271cbb4071671e5a474e7d4f1622b186f
for name in C en_US tr_TR de_DE cs_CZ; do
    I18NPATH="$source_root/localedata" localedef --no-archive --no-warnings=ascii \
        -f "$source_root/localedata/charmaps/UTF-8" -i "$source_root/localedata/locales/$name" \
        "$work/locales/icod_${revision}_$name.UTF-8"
done
"${CC:-cc}" -std=c11 -O2 -Wall -Wextra -Werror tools/LocaleCharacterData/oracle.c -o "$work/oracle"
export LOCPATH="$work/locales"
"$work/oracle" C "$work/input/C.bin" "$work/input/C.families"
for name in C en_US tr_TR de_DE cs_CZ; do
    "$work/oracle" "icod_${revision}_$name.UTF-8" "$work/input/$name.UTF-8.bin" "$work/input/$name.UTF-8.families"
done
dotnet build tools/LocaleCharacterData/LocaleCharacterData.csproj -c Release -m:1 -p:UseSharedCompilation=false
tool=tools/LocaleCharacterData/bin/Release/net10.0/LocaleCharacterData.dll
dotnet "$tool" "$work/input" "$output"
sh tools/LocaleCharacterData/test.sh "$work/input" "$work/oracle" "$output"
