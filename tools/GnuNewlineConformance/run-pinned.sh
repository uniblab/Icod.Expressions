#!/bin/sh
set -eu
root=$(CDPATH= cd -- "$(dirname -- "$0")/../.." && pwd)
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT HUP INT TERM
cd "$root"
# Reuse the frozen runner's single build without changing that audited script.
TMPDIR="$work" sh tools/GnulibRegexOracle/run.sh
set -- "$work"/*/oracle
if test "$#" -ne 1 || ! test -d "$1"; then
    echo 'Expected one isolated Gnulib oracle build.' >&2
    exit 1
fi
oracle=$1
checkout=$(dirname "$oracle")/gnulib
revision=fb7312fa8d3df29f0ca0678f669b9a5b88a078ec
test "$(git -C "$checkout" rev-parse HEAD)" = "$revision"
(
    cd "$oracle"
    cc -std=c11 -Wall -Wextra -Werror -DHAVE_CONFIG_H -I. -Igllib \
        "$root/tools/GnuNewlineConformance/oracle.c" gllib/libgnu.a -o "$work/newline-oracle"
    cc -std=c11 -Wall -Wextra -Werror -DHAVE_CONFIG_H -I. -Igllib \
        "$root/tools/GnuNewlineConformance/profile-oracle.c" gllib/libgnu.a -o "$work/profile-oracle"
    symbol=$(nm gllib/regex.o | grep -E ' [TW] [^ ]*regcomp$' | head -n 1)
    test -n "$symbol"
    name=${symbol##* }
    nm "$work/newline-oracle" | grep -F " $name" | grep -Eq ' [TW] '
    nm "$work/profile-oracle" | grep -F " $name" | grep -Eq ' [TW] '
)
printf 'GNU newline oracle linked to included regex at %s.\n' "$revision"
dotnet run --project tools/GnuNewlineConformance -c "${CONFIGURATION:-Staging}" -- --oracle "$work/newline-oracle"
dotnet run --project tools/GnuNewlineConformance -c "${CONFIGURATION:-Staging}" --no-build -- --brackets-oracle "$work/newline-oracle"
dotnet run --project tools/GnuNewlineConformance -c "${CONFIGURATION:-Staging}" --no-build -- --anchors-oracle "$work/newline-oracle"
dotnet run --project tools/GnuNewlineConformance -c "${CONFIGURATION:-Staging}" --no-build -- --limited-oracle "$work/newline-oracle"
dotnet run --project tools/GnuNewlineConformance -c "${CONFIGURATION:-Staging}" --no-build -- --references-oracle "$work/newline-oracle"
dotnet run --project tools/GnuNewlineConformance -c "${CONFIGURATION:-Staging}" --no-build -- --operators-oracle "$work/newline-oracle"
dotnet run --project tools/GnuNewlineConformance -c "${CONFIGURATION:-Staging}" --no-build -- --captures-oracle "$work/newline-oracle"
dotnet run --project tools/GnuNewlineConformance -c "${CONFIGURATION:-Staging}" --no-build -- --dot-oracle "$work/newline-oracle"
dotnet run --project tools/GnuNewlineConformance -c "${CONFIGURATION:-Staging}" --no-build -- --negated-newline-oracle "$work/newline-oracle"
dotnet run --project tools/GnuNewlineConformance -c "${CONFIGURATION:-Staging}" --no-build -- --classes-oracle "$work/newline-oracle"
dotnet run --project tools/GnuNewlineConformance -c "${CONFIGURATION:-Staging}" --no-build -- --intervals-oracle "$work/newline-oracle"
dotnet run --project tools/GnuNewlineConformance -c "${CONFIGURATION:-Staging}" --no-build -- --plus-question-oracle "$work/newline-oracle"
dotnet run --project tools/GnuNewlineConformance -c "${CONFIGURATION:-Staging}" --no-build -- --interval-braces-oracle "$work/newline-oracle"
dotnet run --project tools/GnuNewlineConformance -c "${CONFIGURATION:-Staging}" --no-build -- --group-parentheses-oracle "$work/newline-oracle"
dotnet run --project tools/GnuNewlineConformance -c "${CONFIGURATION:-Staging}" --no-build -- --alternation-bars-oracle "$work/newline-oracle"
dotnet run --project tools/GnuNewlineConformance -c "${CONFIGURATION:-Staging}" --no-build -- --unmatched-parentheses-oracle "$work/newline-oracle"
dotnet run --project tools/GnuNewlineConformance -c "${CONFIGURATION:-Staging}" --no-build -- --invalid-intervals-oracle "$work/newline-oracle"
dotnet run --project tools/GnuNewlineConformance -c "${CONFIGURATION:-Staging}" --no-build -- --repetition-contexts-oracle "$work/newline-oracle"
dotnet run --project tools/GnuNewlineConformance -c "${CONFIGURATION:-Staging}" --no-build -- --profiles-oracle "$work/profile-oracle"
