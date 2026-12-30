#!/bin/sh
# Replay the four private locales with the GNU API on both builds.
set -eu
export LANG=C LC_ALL=C
test "$#" -eq 4 || { echo 'Usage: observe.sh PRIVATE_LOCALES LIBC_ORACLE GNULIB_ORACLE OUTPUT' >&2; exit 2; }
export LOCPATH="$(CDPATH= cd -- "$1" && pwd)"
libc=$(realpath "$2")
gnulib=$(realpath "$3")
mkdir -p "$4"
out=$(CDPATH= cd -- "$4" && pwd)
cd "$(dirname "$0")/../.."
inventory=tools/LocaleInventory/reference/native-capabilities.json
profiles=tests/Gnu/canonical-profiles.json
cases=tools/GnuLocaleBrackets/cases.tsv
test "$out" != "$(realpath tools/GnuLocaleBrackets)"
check_file() {
    printf '%s  %s\n' "$1" "$2" | sha256sum --check --status
}
test "$(ldd --version | sed -n '1p')" = "$(jq -r .referenceRuntime "$inventory")"
test "$(uname -m)" = x86_64
check_file "$(jq -r .profileDefinitionsSha256 "$inventory")" "$profiles"
check_file "$(jq -r .oracleSourceSha256 "$inventory")" tools/LocaleInventory/oracle.c
check_file "$(jq -r .elementInventorySha256 src/Internal/Locales/Collation/collation-data.json)" tools/LocaleInventory/reference/elements.tsv
jq -r '.profiles[] | [.name, .mask, (.bits | index("RE_NO_BK_PARENS") != null)] | @tsv' "$profiles" > "$out/masks"
basic=$(awk -F '\t' '$1=="PosixBasic" {print $2}' "$out/masks")
test -n "$basic"
awk -F '\t' '
    BEGIN { OFS="\t"; for(i=1;i<=255;i++) hex[sprintf("%c",i)]=sprintf("%02x",i) }
    function encode(s,   result,i) {
        if (s ~ /^hex:([0-9a-f][0-9a-f])+$/) return substr(s,5)
        result=""; for(i=1;i<=length(s);i++) result=result hex[substr(s,i,1)]; return result
    }
    NR==FNR { profile[++n]=$1; mask[n]=$2; bare[n]=$3; next }
    FNR==1 { next }
    NF!=4 || seen[$1]++ || $2!~/^[01]$/ { exit 2 }
    {
        for(p=1;p<=n;p++) {
            pattern=$3
            if(bare[p]=="false") gsub(/[()]/, "\\\\&", pattern)
            print $1 "/" profile[p],"gnu",mask[p],$2,encode(pattern),encode($4)
        }
    }
' "$out/masks" "$cases" > "$out/requests"
cut -f1 "$out/requests" > "$out/ids"
printf 'locale\torderHex\n' > "$out/ascii.tsv"
for engine in glibc included-gnulib; do
    if test "$engine" = glibc; then oracle=$libc; else oracle=$gnulib; fi
    "$oracle" --describe > "$out/descriptor"
    jq -r --arg e "$engine" '.oracleDescriptions[$e][]' "$inventory" > "$out/expected"
    cmp "$out/expected" "$out/descriptor"
    for name in en_US de_DE tr_TR cs_CZ; do
        reference=$(jq -er --arg locale "$name.UTF-8" --arg engine "$engine" \
            '.runs[] | select(.engine==$engine and .locale==$locale) | .referenceName' "$inventory")
        for category in LC_CTYPE LC_COLLATE; do
            hash=$(jq -er --arg ref "$reference" --arg engine "$engine" --arg file "$category" \
                '.runs[] | select(.engine==$engine and .referenceName==$ref) | .compiledFiles[] | select(.path==$file) | .sha256' "$inventory")
            check_file "$hash" "$LOCPATH/$reference/$category"
        done
        if test "$engine" = glibc; then
            # The pinned x86-64 LC_COLLATE header points to COLLSEQMB in section 16.
            file="$LOCPATH/$reference/LC_COLLATE"
            offset=$(od -An -j72 -N4 -tu4 "$file" | tr -d ' ')
            printf '%s.UTF-8\t%s\n' "$name" "$(od -An -v -j "$offset" -N128 -tx1 "$file" | tr -d ' \n')" >> "$out/ascii.tsv"
        fi
        "$oracle" "$reference" < "$out/requests" > "$out/$engine-$name"
        cut -f1 "$out/$engine-$name" > "$out/actual-ids"
        cmp "$out/ids" "$out/actual-ids"
        # The first 22 cases repeat the GNU portion of the original inventory.
        jq -r --arg e "$engine" --arg ref "$reference" '
            .runs[] | select(.engine==$e and .referenceName==$ref) | .features | to_entries[] |
            select(.key | test("^(bre|ere)/") | not) | [(.key | split("/") | reverse | join("/")), .value] | @tsv
        ' "$inventory" | sort > "$out/inventory-expected"
        head -n 286 "$out/$engine-$name" | sort > "$out/inventory-actual"
        cmp "$out/inventory-expected" "$out/inventory-actual"
        cut -f2 "$out/$engine-$name" > "$out/$engine-$name.results"
        # Every declared sequence must match its complete byte span as an
        # explicit symbol, equivalence representative and equal range.
        awk -F '\t' -v locale="$name" -v engine="$engine" -v basic="$basic" -v expected="$out/element-expected" '
            BEGIN { OFS="\t" }
            NR>1 && ($1 !~ /cs_CZ$/ || locale=="cs_CZ") {
                symbol="5b2e" $4 "2e5d"
                terms[1]=symbol; terms[2]="5b3d" $4 "3d5d"; terms[3]=symbol "2d" symbol
                for(i=1;i<=3;i++) {
                    id=$3 "/" i
                    print id,"gnu",basic,"0","5e5b" terms[i] "5d24",$4
                    print id,(engine=="glibc" ? "M:0," length($4)/2 : "E:REG_ECOLLATE") > expected
                }
            }
        ' tools/LocaleInventory/reference/elements.tsv > "$out/elements.in"
        "$oracle" "$reference" < "$out/elements.in" > "$out/$engine-$name.elements"
        cmp "$out/element-expected" "$out/$engine-$name.elements"
    done
done
# Coalesce profiles only when every column is identical for this case.
paste "$out/ids" "$out/glibc-en_US.results" "$out/glibc-de_DE.results" "$out/glibc-tr_TR.results" "$out/glibc-cs_CZ.results" \
    "$out/included-gnulib-en_US.results" "$out/included-gnulib-de_DE.results" "$out/included-gnulib-tr_TR.results" "$out/included-gnulib-cs_CZ.results" |
awk -F '\t' '
    BEGIN { OFS="\t"; print "id","profiles","libc-en","libc-de","libc-tr","libc-cs","included-en","included-de","included-tr","included-cs" }
    {
        split($1, parts, "/"); id=parts[1]; profile=parts[2]
        row=substr($0, length($1)+2)
        key=id SUBSEP row
        if(!(key in names)) { order[++n]=key; ids[key]=id; values[key]=row }
        names[key]=names[key] (names[key] ? "," : "") profile
        counts[key]++
    }
    END { for(i=1;i<=n;i++) { k=order[i]; print ids[k],(counts[k]==13 ? "*" : names[k]),values[k] } }
' > "$out/results.tsv"
sha256sum "$libc" "$gnulib" | sed 's|  .*/|  |' > "$out/oracle-binaries.sha256"
