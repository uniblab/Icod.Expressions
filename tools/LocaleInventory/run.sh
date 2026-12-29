#!/bin/sh
set -eu
if test "$#" -ne 2; then
    echo 'Usage: sh tools/LocaleInventory/run.sh PINNED_GLIBC_CHECKOUT OUTPUT_DIRECTORY' >&2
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
tool=tools/LocaleInventory/bin/Release/net10.0/LocaleInventory.dll
# Verify source identity and every input before invoking localedef.
dotnet "$tool" sources "$source_root" "$output"
mkdir "$work/locales"
revision=$(git -C "$source_root" rev-parse HEAD)
for name in en_US tr_TR de_DE cs_CZ; do
    I18NPATH="$source_root/localedata" localedef --no-archive --no-warnings=ascii \
        -f "$source_root/localedata/charmaps/UTF-8" \
        -i "$source_root/localedata/locales/$name" "$work/locales/icod_${revision}_$name.UTF-8"
done
# Import only the regex module. The larger upstream regex-tests helper graph
# requires S_TYPEISTMO on this reference host; no upstream test code is patched.
git init -q "$work/gnulib"
git -C "$work/gnulib" remote add origin https://github.com/coreutils/gnulib.git
git -C "$work/gnulib" fetch --quiet --depth=1 origin fb7312fa8d3df29f0ca0678f669b9a5b88a078ec
git -C "$work/gnulib" checkout --quiet --detach FETCH_HEAD
test "$(git -C "$work/gnulib" rev-parse HEAD)" = fb7312fa8d3df29f0ca0678f669b9a5b88a078ec
test "$(git -C "$work/gnulib" hash-object tests/test-regex.c)" = 0ab97819d2cdf3b29f5f4b989d1c33e0bd157f36
oracle=$work/oracle
"$work/gnulib/gnulib-tool" --create-testdir --dir="$oracle" regex > "$output/gnulib-bootstrap.log" 2>&1
(
    cd "$oracle"
    ./configure --with-included-regex > "$output/gnulib-configure.log" 2>&1
    make -j2 -C gllib > "$output/gnulib-build.log" 2>&1
)
"${CC:-cc}" -std=c11 -O2 -Wall -Wextra -Werror tools/LocaleInventory/oracle.c -o "$work/libc-oracle"
"${CC:-cc}" -std=c11 -O2 -Wall -Wextra -Werror -DHAVE_CONFIG_H \
    -I"$oracle" -I"$oracle/gllib" tools/LocaleInventory/oracle.c \
    "$oracle/gllib/libgnu.a" -o "$work/gnulib-oracle"
symbol=$(nm "$oracle/gllib/regex.o" | awk '$2 ~ /^[TW]$/ && $3 ~ /regcomp$/ { print $3; exit }')
test -n "$symbol"
nm "$work/gnulib-oracle" | awk -v symbol="$symbol" '$2 ~ /^[TW]$/ && $3 == symbol { found=1 } END { exit !found }'
dotnet "$tool" observe "$source_root" "$output" "$work/locales" "$work/libc-oracle" "$work/gnulib-oracle"
sh tools/LocaleInventory/test.sh "$source_root" "$work/locales" "$work/libc-oracle" "$work/gnulib-oracle" "$output"
# Executable hashes identify this run; debug/build paths can change them without
# changing the separately reproducible capability transcript.
sha256sum "$work/libc-oracle" "$work/gnulib-oracle" | sed "s|$work/||" > "$output/oracle-binaries.sha256"
