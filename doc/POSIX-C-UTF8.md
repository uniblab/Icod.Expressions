# Opt-in C.UTF-8 for strict BRE and ERE

Use `Locale.CUtf8` when a pattern needs Unicode character classes and
single-scalar case matching in code-point order. The default `Locale.C`
keeps the [ASCII class and case rules](POSIX-C-LOCALE.md). Both profiles
accept UTF-8 input. The example below uses the same input with both locales.

```csharp
using Icod.Expressions.Posix;
using Bre = Icod.Expressions.Bre;
using Ere = Icod.Expressions.Ere;

var options = new PosixRegularExpressionOptions {
    Locale = Locale.CUtf8,
    IgnoreCase = true
};
var ascii = Ere.Provider.Default.Compile( "[[:alpha:]]+" ).Expression!;
var wide = Ere.Provider.Default.Compile( "[[:alpha:]]+", options ).Expression!;
var pair = Bre.Provider.Default.Compile( @"^\([[:alpha:]]\)\1$", options ).Expression!;

var first = ascii.Match( "café"u8.ToArray() ).Match!;  // "caf", 3 bytes
var word = wide.Match( "café"u8.ToArray() ).Match!;    // "café", 5 bytes
var match = pair.Match( "Kk"u8.ToArray() ).Match!;     // 4 bytes, first capture 3 bytes
```

The locale is fixed at compile time. It applies to both the short and
original [provider names](POSIX-PROVIDERS.md), including asynchronous
compilation. Unknown enum values throw `ArgumentOutOfRangeException`.
An expression can be shared across threads regardless of current culture.
For GNU syntax, use the [GNU C.UTF-8 factory](GNU-C-UTF8.md). It has its
own case comparison, class names and range rules.

## What the profile means

The reference is the [glibc 2.41 C.UTF-8 locale](https://sources.debian.org/src/glibc/2.41-12%2Bdeb13u4/localedata/locales/C/).
It combines international character data with
[code-point collation](https://sourceware.org/pipermail/glibc-cvs/2021q3/074859.html).
The library includes a fixed snapshot of character membership and case
relationships. No installed locale, ICU or native regex library is needed
to use it. The snapshot is the same on every supported .NET target.

| Rule | `Locale.C` | `Locale.CUtf8` |
|---|---|---|
| `[[:alpha:]]` | ASCII letters | Includes `é`, `中`, `𐐨` and Arabic-Indic `٣` |
| `[[:digit:]]` and `[[:xdigit:]]` | ASCII | ASCII |
| `[[:space:]]` | ASCII whitespace | Includes U+2003 EM SPACE, excludes U+00A0 NO-BREAK SPACE |
| `[[:combining:]]` and `[[:combining_level3:]]` | Invalid class | Two additional classes from the locale's `LC_CTYPE` |
| `é` with `IgnoreCase` | Matches `é` | Matches `é` and `É` |
| `[A-Z]` with `IgnoreCase` | ASCII letters | Also includes `K`, `ſ`, `İ` and `ı` |
| `[[=e=]]` | Accent-sensitive | Accent-sensitive |
| `[[.ch.]]` | Unsupported | Unsupported |

### Classes, case and repetition

The twelve standard classes and the two additional names use exact,
lowercase spellings. Classification follows `wctype` and `iswctype`.
For example, a character classified as alphabetic can belong to neither
`upper` nor `lower`. `IgnoreCase` keeps `中` out of both of these classes.

[XBD 4.1](https://pubs.opengroup.org/onlinepubs/9799919799/basedefs/V1_chap04.html)
defines case counterparts through uppercase and lowercase mappings.
For deterministic, symmetric comparisons, the managed profile groups
each scalar with everything reachable in either direction through the
locale's simple `towupper` and `towlower` mappings. This transitive closure
is an explicit library choice. For example, `Σ`, `σ` and `ς` form one group,
and `I`, `i`, `İ` and `ı` form another. `ß` can match `ẞ` but never expands to
`ss`. The same rule applies to prefix searches, literals, brackets, named
classes, BRE backreferences and single-character equivalence classes.

Case matching always compares the original decoded units. There is no
normalization, grapheme segmentation or expansion into multiple characters.
Precomposed `é` and `e` followed by U+0301 remain distinct. One dot consumes
one scalar in valid UTF-8. Captures and repetitions use the existing
[POSIX selection rules](POSIX-CAPTURES.md).

### Brackets and collation

[XBD 9.3.5 and 9.4.5](https://pubs.opengroup.org/onlinepubs/9799919799/basedefs/V1_chap09.html)
leave range behavior outside the POSIX locale unspecified. This profile
accepts inclusive scalar intervals and rejects reversed endpoints before
case matching. Under `IgnoreCase` it checks every case counterpart of the
subject against the original endpoints. For example, `[À-Ö]` matches `é`
through `É` and still excludes `e`. Negation applies after case closure.
`NewLineSensitive` continues to exclude LF from dot and negated lists.

Each collating symbol or equivalence class names exactly one scalar.
The sole equivalent scalar before case matching is the scalar itself.
Multi-scalar names still report `UnsupportedCollatingElement` at the inner
opening bracket. Language-specific sorting, contractions and accent
insensitivity are outside this profile.

The separate [locale-support plan](LOCALE-SUPPORT-PLAN.md) defines future
language-specific profiles and variable-width collating elements. It preserves
this profile's scalar-order collation, fixed data and case families; it adds
no currently selectable locale.

### Decoding and coordinates

[Decoding](INPUT-DECODING.md) happens separately from classification.
Strings retain UTF-16 offsets. UTF-8 and raw bytes retain original byte
offsets, including for prepared inputs. A raw byte `E9` represents U+00E9
and therefore matches `[[:alpha:]]` under this profile. In UTF-8 mode that
single byte is incomplete. The default preserves it as an opaque unit that
belongs to no class. Replacement classifies U+FFFD and returns the original
bytes. Throw mode reports the offending bytes and their source position.

## Evidence and reproduction

The [byte-domain suite](BYTE-DOMAIN-QUALIFICATION.md) separately qualifies raw
bytes versus valid UTF-8 scalar widths, BRE references across the Latin-1
domain and capture/exception behavior for every malformed first byte under
both named locales. These input-policy checks retain independent expected
source spans and do not infer POSIX requirements from malformed native input.
The [bracket-domain suite](BRACKET-DOMAIN-QUALIFICATION.md) independently checks
original ranges, literal backslashes, case families outside Latin-1 and the
source widths of captured bracket matches through both grammars.
The [collating-name checks](COLLATING-NAME-QUALIFICATION.md) also exercise names
for the case families, supplementary bounds and replacement/private-use scalars.

The [managed subset](../tests/Conformance/PosixCUtf8Tests.cs) contains
156 outcomes per target. Its [50 whole-match examples](../tests/Conformance/PosixCUtf8Corpus.cs)
run through both grammars and have independent managed and glibc columns.
On glibc 2.41 the native runner records 72 agreements and 28 differences.
The counts include both dialects.

| Difference | Cases | Observed native result |
|---|---:|---|
| Case closure | 10 | Different membership for Kelvin sign, dotted I or capital sharp S |
| Uncased letters | 4 | Both folded case classes match `中` |
| Additional locale classes | 6 | `regcomp` returns `REG_ECTYPE` for both additional class names |
| Non-ASCII endpoints, symbols and equivalence | 8 | `regcomp` returns `REG_ECOLLATE` for the selected multibyte examples |

Run the focused tests on any supported platform. The second command also
runs the independent native comparisons on Linux with glibc and C.UTF-8.

```sh
dotnet test tests/Icod.Expressions.Tests.csproj -c Release -f net10.0 \
  --filter FullyQualifiedName~PosixCUtf8Tests
sh tools/PosixConformance/run.sh
```

### Numbered captures and backreferences

The [capture corpus](../tests/Conformance/PosixCUtf8CaptureCorpus.cs) records
independent managed and glibc byte spans for 14 BRE and 12 ERE searches.
Each result lists the whole match followed by the groups in opening-parenthesis
order. A span includes its start and excludes its end. An empty capture has
equal offsets, an absent group has `[-1,-1]`, and an empty list means no match.
The [managed tests](../tests/Conformance/PosixCUtf8Tests.Captures.cs) check the
original values and offsets in strings and ordinary and prepared UTF-8 input.
They also check the whole match with numbered results suppressed.

On glibc 2.41, 20 capture observations agree and six differ.

| Difference | Cases | Example |
|---|---:|---|
| Case closure | 3 | The folded BRE `^\(.\)\1$` matches both `kK` and `Kk` under the managed profile. Group 1 occupies one byte and three bytes respectively. glibc finds neither match. |
| Subpattern selection | 1 | On `éé`, the ERE `(é\|éé)(é*)` assigns both characters to group 1. glibc reports one character in each group. |
| Repeated capture scope | 2 | On `xéaé`, the ERE `(é(a)?)+` finishes with group 2 absent. glibc reports the earlier `a`. In the corresponding BRE scope test, reusing an earlier capture changes whether the backreference can match. |

The [capture rules](POSIX-CAPTURES.md) govern subpattern priority and final
parent scope. The [profile's case closure](#classes-case-and-repetition)
governs folded comparisons. The native runner checks every returned byte offset
against the glibc column, including offsets of participating empty groups.

Two independent enumerations run on every .NET target. The BRE check tries
all 225 ordered pairs of 15 scalars with and without case folding. It uses
handwritten case families to predict whether the reference matches and checks
the width of the original capture. The ERE check partitions each of 336
two- to four-character subjects between two groups of one or two characters.
It derives the split from character counts under greedy and `Minimal` rules,
then verifies the UTF-16 and UTF-8 offsets. Its alphabet contains one-, two-,
three- and four-byte characters.

### Reproducing the data

The [generator](../tools/PosixConformance/c-utf8-data.c) uses the public
locale functions. The checked-in [tables](../src/Internal/Posix/CUtf8Data.g.cs)
were generated on Debian with glibc `2.41-12+deb13u6`. To compare the
snapshot without overwriting it, run the following on a matching reference
host from the repository root.

```sh
set -eu
work=$(mktemp -d)
trap 'rm -rf "$work"' EXIT HUP INT TERM
cc -std=c11 -O2 -Wall -Wextra -Werror tools/PosixConformance/c-utf8-data.c -o "$work/generate"
"$work/generate" > "$work/CUtf8Data.g.cs"
cmp "$work/CUtf8Data.g.cs" src/Internal/Posix/CUtf8Data.g.cs
"$work/generate" --reference > "$work/reference"
sha256sum "$work/reference"
```

For every Unicode scalar in ascending order the reference stream records
a two-byte class mask and the three-byte minimum member of its case family,
both little-endian. The [data tests](../tests/Conformance/PosixCUtf8Tests.Data.cs)
reconstruct that stream using the compiled implementation for all 1,112,064
scalars and check its digest. They also verify the cycles of 1,423 pairs,
24 triples and four groups of four. A data upgrade requires reviewing
changes to membership, case relationships and native observations together.
