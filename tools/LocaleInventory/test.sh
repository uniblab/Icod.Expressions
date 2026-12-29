#!/bin/sh
set -eu
if test "$#" -ne 5; then
    echo 'Usage: test.sh SOURCE LOCALE_ROOT LIBC_ORACLE GNULIB_ORACLE OUTPUT' >&2
    exit 2
fi
source_root=$1
locale_root=$2
libc=$3
gnulib=$4
observed=$5
root=$(CDPATH= cd -- "$(dirname "$0")/../.." && pwd)
cd "$root"
tool=tools/LocaleInventory/bin/Release/net10.0/LocaleInventory.dll
cmp "$source_root/localedata/unicode-gen/unicode-license.txt" tools/LocaleInventory/UNICODE-LICENSE.txt
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT HUP INT TERM
expect_failure() {
    message=$1
    shift
    if "$@" > "$work/result" 2>&1; then
        echo "Expected rejection: $message" >&2
        exit 1
    fi
    case $(cat "$work/result") in
        *"$message"*) ;;
        *) cat "$work/result" >&2; exit 1 ;;
    esac
}
expect_failure 'Wrong glibc source revision.' dotnet "$tool" sources "$root" "$work/wrong-source"
git clone --quiet --shared --no-checkout "$source_root" "$work/dirty-source"
git -C "$work/dirty-source" sparse-checkout set --no-cone /localedata/locales/en_US
git -C "$work/dirty-source" checkout --quiet --detach 74f59e9271cbb4071671e5a474e7d4f1622b186f
printf '\n%% Deliberate negative test.\n' >> "$work/dirty-source/localedata/locales/en_US"
expect_failure 'Modified glibc source checkout.' dotnet "$tool" sources "$work/dirty-source" "$work/dirty-output"
expect_failure 'Wrong native oracle build identity.' dotnet "$tool" observe "$source_root" "$work/wrong-oracle" "$locale_root" "$libc" "$libc"
mkdir "$work/empty-locales"
expect_failure 'Missing private locale categories.' dotnet "$tool" observe "$source_root" "$work/missing-locale" "$work/empty-locales" "$libc" "$gnulib"
for oracle in "$libc" "$gnulib"; do
    expect_failure 'Expected glibc 2.41 and the requested UTF-8 locale.' \
        env LOCPATH="$work/empty-locales" "$oracle" icod_74f59e9271cbb4071671e5a474e7d4f1622b186f_en_US.UTF-8
    expect_failure 'Expected glibc 2.41 and the requested UTF-8 locale.' "$oracle" C
done
mkdir "$work/changed-record"
cp "$observed/source-inventory.json" "$work/changed-record/source-inventory.json"
printf '\n' >> "$work/changed-record/source-inventory.json"
expect_failure 'Inventory differs: source-inventory.json' dotnet "$tool" verify "$observed" "$work/changed-record"
printf 'Inventory guards passed: nine rejection cases and the upstream Unicode notice identity.\n'
