#!/bin/sh
# Validate the input identities even when replaying previously built runners.
set -eu
export LANG=C LC_ALL=C
case "$#:${5-}" in
    4:) dir=tools/GnuLocaleSelection ;;
    5:--execution) dir=tools/GnuLocaleExecution ;;
    5:--quoted) dir=tools/GnuLocaleQuoted ;;
    *) echo 'Usage: observe.sh PRIVATE_LOCALES LIBC_ORACLE GNULIB_ORACLE OUTPUT [--execution|--quoted]' >&2; exit 2 ;;
esac
export LOCPATH="$(CDPATH= cd -- "$1" && pwd)"
libc=$(realpath "$2")
gnulib=$(realpath "$3")
mkdir -p "$4"
out=$(realpath "$4")
cd "$(dirname "$0")/../.."
shift 4
# All modes write results.tsv. Keep the observations separate from every fixture.
for fixture in tools/GnuLocaleBrackets tools/GnuLocaleSelection tools/GnuLocaleExecution tools/GnuLocaleQuoted; do
    test "$out" != "$(realpath "$fixture")"
done
inventory=tools/LocaleInventory/reference/native-capabilities.json
test "$(uname -m)" = x86_64
test "$(ldd --version | sed -n '1p')" = "$(jq -r .referenceRuntime "$inventory")"
nm "$libc" | awk '$1=="U" && $2 ~ /^re_search@GLIBC_/ { found=1 } END { exit !found }'
nm "$gnulib" | awk '$2 ~ /^[TW]$/ && $3=="rpl_re_search" { found=1 } END { exit !found }'
printf '%s  %s\n' "$(jq -er .profileDefinitionsSha256 "$inventory")" tests/Gnu/canonical-profiles.json | sha256sum --check --status
jq -r '.profiles[] | [.name, .mask, (.bits | index("RE_NO_BK_PARENS")!=null),
    (.bits | (index("RE_NO_BK_BRACES")!=null or index("RE_INTERVALS")==null)),
    (.bits | index("RE_NO_BK_VBAR")!=null)] | @tsv' tests/Gnu/canonical-profiles.json > "$out/masks"
if test "$#" -eq 0; then
    awk -f "$dir/requests.awk" "$out/masks" "$dir/cases.tsv" "$dir/families.tsv" > "$out/requests.tsv"
    test "$(wc -l < "$out/requests.tsv")" -eq 65026
elif test "$1" = --quoted; then
    # Quoted letters use the ordinary selection protocol and register columns.
    shift
    awk -f "$dir/expand.awk" "$dir/letters.tsv" > "$out/cases.tsv"
    dir=tools/GnuLocaleSelection
    awk -f "$dir/requests.awk" "$out/masks" "$out/cases.tsv" > "$out/requests.tsv"
    test "$(wc -l < "$out/requests.tsv")" -eq 9152
else
    awk -f "$dir/requests.awk" "$out/masks" "$dir/cases.tsv" > "$out/requests.tsv"
    test "$(wc -l < "$out/requests.tsv")" -eq 95056
fi
cut -f1 "$out/requests.tsv" > "$out/ids"
for locale in en_US de_DE tr_TR cs_CZ; do
    reference=$(jq -er --arg l "$locale.UTF-8" '.runs[] | select(.engine=="glibc" and .locale==$l) | .referenceName' "$inventory")
    for category in LC_CTYPE LC_COLLATE; do
        hash=$(jq -er --arg ref "$reference" --arg file "$category" \
            '.runs[] | select(.engine=="glibc" and .referenceName==$ref) | .compiledFiles[] | select(.path==$file) | .sha256' "$inventory")
        printf '%s  %s\n' "$hash" "$LOCPATH/$reference/$category" | sha256sum --check --status
    done
    "$libc" "$reference" "$@" < "$out/requests.tsv" > "$out/glibc-$locale"
    "$gnulib" "$reference" "$@" < "$out/requests.tsv" > "$out/included-$locale"
    cut -f1 "$out/glibc-$locale" > "$out/actual-ids"
    cmp "$out/ids" "$out/actual-ids"
    paste "$out/glibc-$locale" "$out/included-$locale" > "$out/joined"
    awk -v locale="$locale" -f "$dir/collect.awk" "$out/joined" > "$out/rows-$locale"
done
awk -f tools/GnuLocaleSelection/group.awk "$out/masks" "$out/rows-en_US" "$out/rows-de_DE" "$out/rows-tr_TR" "$out/rows-cs_CZ" > "$out/results.tsv"
sha256sum "$libc" "$gnulib" | sed 's|  .*/|  |' > "$out/oracle-binaries.sha256"
