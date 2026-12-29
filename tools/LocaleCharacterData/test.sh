#!/bin/sh
set -eu
input=$1
oracle=$2
generated=$3
tool=tools/LocaleCharacterData/bin/Release/net10.0/LocaleCharacterData.dll
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT HUP INT TERM
mkdir "$work/truncated" "$work/changed" "$work/closure"
# Each failure occurs at the first profile; copy only the required inputs.
printf x > "$work/truncated/C.bin"
cp "$input/C.bin" "$work/changed/C.bin"
printf x | dd of="$work/changed/C.bin" bs=1 seek=0 conv=notrunc 2>/dev/null
cp "$input/C.bin" "$work/closure/C.bin"
cp "$input/C.families" "$work/closure/C.families"
printf x | dd of="$work/closure/C.families" bs=1 seek=0 conv=notrunc 2>/dev/null
expect_failure() {
    message=$1; shift
    if "$@" > "$work/result" 2>&1; then echo "Expected rejection: $message" >&2; exit 1; fi
    case $(cat "$work/result") in *"$message"*) ;; *) cat "$work/result" >&2; exit 1 ;; esac
}
expect_failure 'Truncated or oversized scalar stream.' dotnet "$tool" "$work/truncated" "$work/out1"
expect_failure 'Pinned raw digest differs: C' dotnet "$tool" "$work/changed" "$work/out2"
expect_failure 'Native case components differ: C' dotnet "$tool" "$work/closure" "$work/out3"
expect_failure 'Expected glibc 2.41' "$oracle" icod_missing_locale "$work/missing.bin" "$work/missing.families"
dotnet "$tool" "$input" "$work/replay"
for file in AsciiData.g.cs InternationalData.g.cs TurkishData.g.cs character-data.json; do cmp "$generated/$file" "$work/replay/$file"; done
printf 'Character-data reproduction and four corruption/environment guards passed.\n'
