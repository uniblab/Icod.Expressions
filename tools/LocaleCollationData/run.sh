#!/bin/sh
set -eu
ulimit -c 0
export LC_ALL=C
export LANG=C
test "$(getconf GNU_LIBC_VERSION)" = "glibc 2.41"
test "$#" -eq 2 || { echo 'Usage: run.sh PINNED_GLIBC_CHECKOUT OUTPUT_DIRECTORY' >&2; exit 2; }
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
cmp "$work/audit/elements.tsv" tools/LocaleInventory/reference/elements.tsv
mkdir "$work/locales"
revision=74f59e9271cbb4071671e5a474e7d4f1622b186f
for name in en_US de_DE tr_TR cs_CZ; do
    I18NPATH="$source_root/localedata" localedef --no-archive --no-warnings=ascii \
        -f "$source_root/localedata/charmaps/UTF-8" -i "$source_root/localedata/locales/$name" \
        "$work/locales/icod_${revision}_$name.UTF-8"
done
dotnet build tools/LocaleCollationData/LocaleCollationData.csproj -c Release -m:1 -p:UseSharedCompilation=false
dotnet tools/LocaleCollationData/bin/Release/net10.0/LocaleCollationData.dll "$root" "$work/locales" "$output"
"${CC:-cc}" -std=c11 -O2 -Wall -Wextra -Werror tools/LocaleInventory/oracle.c -o "$work/oracle"
sh tools/LocaleCollationData/verify-native.sh "$work/oracle" "$work/locales" tools/LocaleCollationData/native-probes.tsv "$work"
# Fail closed on a corrupt compiled input, not just on an unknown locale name.
printf 'x' >> "$work/locales/icod_${revision}_en_US.UTF-8/LC_COLLATE"
if dotnet tools/LocaleCollationData/bin/Release/net10.0/LocaleCollationData.dll "$root" "$work/locales" "$work/invalid" > "$work/invalid.log" 2>&1; then
    echo 'Corrupt collation input was accepted.' >&2
    exit 1
fi
grep -q 'Unpinned compiled locale' "$work/invalid.log"
echo 'Corrupt compiled input rejected.'
