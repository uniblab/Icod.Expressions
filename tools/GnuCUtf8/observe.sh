#!/bin/sh
# Run after the four-language pass has verified the builds and request streams.
set -eu
export LANG=C LC_ALL=C LOCPATH=/usr/lib/locale
test "$#" -eq 5 || { echo 'Usage: observe.sh OUTPUT LIBC_BRACKETS GNULIB_BRACKETS LIBC_SELECTION GNULIB_SELECTION' >&2; exit 2; }
input=$1
out=$input/c-utf8
mkdir -p "$out"
test "$(uname -m)" = x86_64
test "$(ldd --version | sed -n '1p')" = "$(jq -r .referenceRuntime tools/LocaleInventory/reference/native-capabilities.json)"
# Use the installed category files directly, bypassing the locale archive.
(cd "$LOCPATH/C.utf8" && sha256sum --check --status <<'HASHES'
1257597210f43630e7c8a745ae95127e96b93a43515ac5163cab459ddc1664b3  LC_CTYPE
47a5f5359a8f324abc39d69a7f6241a2ac0e2fbbeae5b9c3a756e682b75d087b  LC_COLLATE
HASHES
)
brackets=tools/GnuLocaleBrackets
masks=$input/selection/masks
awk -f "$brackets/requests.awk" "$masks" "$brackets/cases.tsv" tools/GnuCUtf8/cases.tsv > "$out/requests"
test "$(wc -l < "$out/requests")" -eq 2704
cut -f1 "$out/requests" > "$out/ids"
"$2" C.utf8 < "$out/requests" > "$out/libc"
"$3" C.utf8 < "$out/requests" > "$out/included"
for engine in libc included; do
    cut -f1 "$out/$engine" > "$out/actual-ids"
    cmp "$out/ids" "$out/actual-ids"
    cut -f2 "$out/$engine" > "$out/$engine.results"
done
paste "$out/ids" "$out/libc.results" "$out/included.results" |
    awk -v columns='glibc\tincluded' -f "$brackets/group.awk" > "$out/brackets.tsv"

libc=$4
included=$5
for mode in selection execution quoted; do
    set --
    collector=tools/GnuLocaleSelection
    if test "$mode" = execution; then
        set -- --execution
        collector=tools/GnuLocaleExecution
    fi
    requests=$input/$mode/requests.tsv
    "$libc" C.utf8 "$@" < "$requests" > "$out/$mode-libc"
    "$included" C.utf8 "$@" < "$requests" > "$out/$mode-included"
    cut -f1 "$requests" > "$out/ids"
    cut -f1 "$out/$mode-libc" > "$out/actual-ids"
    cmp "$out/ids" "$out/actual-ids"
    cmp "$out/$mode-libc" "$out/$mode-included"
    paste "$out/$mode-libc" "$out/$mode-included" > "$out/joined"
    awk -v locale=C -f "$collector/collect.awk" "$out/joined" > "$out/rows"
    awk -f tools/GnuLocaleSelection/group.awk "$masks" "$out/rows" > "$out/$mode.tsv"
done
