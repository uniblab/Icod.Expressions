#!/bin/sh
set -eu
if test "$#" -ne 4; then
    echo 'Usage: verify-native.sh ORACLE PRIVATE_LOCALE_ROOT PROBES WORK_DIRECTORY' >&2
    exit 2
fi
oracle=$1
export LOCPATH=$2
probes=$3
work=$4
revision=74f59e9271cbb4071671e5a474e7d4f1622b186f
tab=$(printf '\t')
hex() { printf '%s' "$1" | od -An -v -tx1 | tr -d ' \n'; }
column=4
for name in en_US de_DE tr_TR cs_CZ; do
    reference=icod_${revision}_$name.UTF-8
    test -f "$LOCPATH/$reference/LC_COLLATE"
    test -f "$LOCPATH/$reference/LC_CTYPE"
    for grammar in bre ere; do
        tail -n +2 "$probes" | while IFS="$tab" read -r id pattern subject a b c d; do
            printf '%s\t%s\t0\t0\t%s\t%s\n' "$id" "$grammar" "$(hex "$pattern")" "$(hex "$subject")"
        done > "$work/probes.in"
        tail -n +2 "$probes" | cut -f "1,$column" > "$work/probes.expected"
        "$oracle" "$reference" < "$work/probes.in" > "$work/probes.actual"
        cmp "$work/probes.expected" "$work/probes.actual"
    done
    column=$((column + 1))
done
echo '128 independent glibc BRE/ERE observations reproduced.'
