#!/bin/sh
# Build both GNU API oracles and verify the checked-in locale results.
set -eu
export LANG=C LC_ALL=C
ulimit -c 0
test "$#" -eq 3 || { echo 'Usage: run.sh PRIVATE_LOCALES PINNED_GNULIB_CHECKOUT OUTPUT_DIRECTORY' >&2; exit 2; }
locales=$(CDPATH= cd -- "$1" && pwd)
checkout=$(CDPATH= cd -- "$2" && pwd)
mkdir -p "$3"
output=$(CDPATH= cd -- "$3" && pwd)
cd "$(dirname "$0")/../.."
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT
test -z "$(git -C "$checkout" status --porcelain)"
test "$(git -C "$checkout" rev-parse HEAD)" = fb7312fa8d3df29f0ca0678f669b9a5b88a078ec
test "$(git -C "$checkout" hash-object tests/test-regex.c)" = 0ab97819d2cdf3b29f5f4b989d1c33e0bd157f36
dotnet run --file tools/GnuLocaleBrackets/VerifyWeights.cs -- "$locales"
oracle=$work/regex-build
"$checkout/gnulib-tool" --create-testdir --dir="$oracle" regex > "$output/gnulib-bootstrap.log" 2>&1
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
sh tools/GnuLocaleBrackets/observe.sh "$locales" "$work/libc-oracle" "$work/gnulib-oracle" "$output"
cmp tools/GnuLocaleBrackets/ascii.tsv "$output/ascii.tsv"
cmp tools/GnuLocaleBrackets/results.tsv "$output/results.tsv"
echo 'Verified GNU bracket results and single-byte orders.'

# Use the same verified inputs and included regex build for register selection.
selection=tools/GnuLocaleSelection
"${CC:-cc}" -std=c11 -O2 -Wall -Wextra -Werror "$selection/oracle.c" -o "$work/libc-selection"
"${CC:-cc}" -std=c11 -O2 -Wall -Wextra -Werror -DHAVE_CONFIG_H \
    -I"$oracle" -I"$oracle/gllib" "$selection/oracle.c" "$oracle/gllib/libgnu.a" -o "$work/gnulib-selection"
sh "$selection/observe.sh" "$locales" "$work/libc-selection" "$work/gnulib-selection" "$output/selection"
cmp "$selection/results.tsv" "$output/selection/results.tsv"
echo 'Verified GNU locale captures, references and suppression.'
sh "$selection/observe.sh" "$locales" "$work/libc-selection" "$work/gnulib-selection" "$output/execution" --execution
cmp tools/GnuLocaleExecution/results.tsv "$output/execution/results.tsv"
echo 'Verified GNU locale execution flags and boundaries.'
sh "$selection/observe.sh" "$locales" "$work/libc-selection" "$work/gnulib-selection" "$output/quoted" --quoted
cmp tools/GnuLocaleQuoted/results.tsv "$output/quoted/results.tsv"
echo 'Verified GNU locale quoted letters and case folding.'

sh tools/GnuCUtf8/observe.sh "$output" "$work/libc-oracle" "$work/gnulib-oracle" "$work/libc-selection" "$work/gnulib-selection"
for mode in brackets selection execution quoted; do
    cmp "tools/GnuCUtf8/$mode.tsv" "$output/c-utf8/$mode.tsv"
done
echo 'Verified GNU C.UTF-8 brackets, selection, execution and quoted letters.'
