# C-locale byte domain and UTF-8 capture qualification

The [byte-domain suite](../tests/Conformance/ByteDomainTests.cs) extends the
earlier ASCII qualification to every raw byte from `00` through `FF`. It
separately checks strict BRE/ERE source coordinates and malformed UTF-8 policy
under `Locale.C` and `Locale.CUtf8`.

Raw-byte mode maps each byte to its own unit from U+0000 through U+00FF.
UTF-8 mode decodes scalars and applies the selected malformed-input policy.
The same source bytes can therefore have different meanings in the two modes.
Locale selection controls classification and case comparison independently
of decoding.

## GNU C-locale byte observations

All thirteen canonical GNU profiles, including aliases, use a manually reviewed
[byte-policy inventory and independent byte sets](../tests/Conformance/CByteDomainCases.cs).
The sets use numeric ASCII bounds and do not call the engine's character
provider. Each profile checks twenty-nine atoms with a numbered capture:
dot, all twelve standard classes with both polarities, `[A-Z]`, the raw
U+0080 through U+00FF range and both range complements.

| Profiles | Dot accepts NUL | Dot accepts LF |
| --- | --- | --- |
| Emacs | Yes | No |
| GnuAwk, Grep, Egrep, PosixEgrep | Yes | Yes |
| Awk, PosixAwk, Ed, Sed, PosixBasic, PosixMinimalBasic, PosixExtended, PosixMinimalExtended | No | Yes |

Each profile also checks a captured dot followed by `\1` against identical
bytes, bytes differing by XOR `20`, and a literal `1` suffix. Awk and
PosixMinimalExtended keep their literal-digit interpretation. The eleven
reference-enabled profiles check a fixed two-copy interval followed by a
reference, including the final group's original byte offset.

There are 427 profile/pattern combinations. All 256 byte values run with
case folding off/on and capture suppression off/on, giving **437,248 native
observations**. The native and managed raw-byte results are each compared with
the independent expected membership and complete spans. Suppression retains
whole spans and compiled capture counts. Captured values must equal their
original source slices through ordinary/prepared and synchronous/asynchronous
managed byte APIs.

The [profile oracle](../tools/GnuNewlineConformance/profile-oracle.c) uses
GNU's length-based `re_compile_pattern`, `re_search` and `re_match` entry
points, so embedded NUL subjects reach the matcher. Patterns containing high
range endpoints are encoded as Latin-1 bytes for the native C-locale parser.
The batch protocol compiles once, varies selected template positions through
all 256 values and requires exactly 256 result lines. It retains the existing
single-search and all-starts protocols. There is no C-string truncation or
native UTF-8 interpretation in this byte comparison.

These are observations of pinned GNU byte behavior and the managed raw-byte
contract. They do not extend the portable POSIX locale's character repertoire
or make embedded-NUL subjects portable through native POSIX `regexec`.

## Strict BRE/ERE decoding and captures

Both strict grammars and both named locales check a captured dot between
literal prefix/suffix characters for all 256 unit values. Strings retain
UTF-16 positions, raw bytes retain one-byte widths, and valid UTF-8 retains
the original encoded widths. Newline-sensitive mode and suppression have their
own expected results. Dot's NUL exclusion remains explicit.

BRE references additionally check identical and XOR-`20` pairs with and without
case folding. C folds ASCII pairs only. C.UTF-8 also folds the applicable
Latin-1 letter pairs. Sharp S and y-diaeresis have case partners outside those
XOR pairs. Each capture retains the first occurrence's original source width.
The broader [C.UTF-8 capture suite](POSIX-C-UTF8.md#numbered-captures-and-backreferences)
qualifies case families beyond this byte-sized scalar domain.

For every malformed first byte from `80` through `FF`, the suite uses paired
invalid bytes that cannot form a valid UTF-8 sequence. Preserve mode keeps
their opaque identities, so a BRE reference requires the same preserved byte.
Replace mode compares replacement units, allowing distinct malformed bytes
to satisfy the reference while the capture still returns the first original
byte. ERE independently checks two captures with exact source slices.
The sliced input excludes surrounding buffer bytes from decoding and offsets.

Throw mode tests every malformed leading byte after a valid `x` inside a slice.
Synchronous/asynchronous matches and preparation must report index `1` and
the offending byte, even though `.` could match the earlier `x`. This preserves
the [full-input validation and exception contract](INPUT-DECODING.md#utf-8-exception-details).
Malformed-input comparisons are managed policy and have no native POSIX oracle
claim.

## Evidence and reproduction

The suite adds 879 outcomes: 854 GNU profile/pattern/folding combinations,
one inventory check, eight strict source-coordinate cases, four BRE reference
cases, eight malformed-pair cases and four exception cases.
See the [current test requirements](../tests/README.md#current-test-requirements).

```sh
dotnet test tests/Icod.Expressions.Tests.csproj -c Staging -f net10.0 \
  --filter FullyQualifiedName~ByteDomainTests
dotnet run --project tools/GnuNewlineConformance -c Staging -- \
  --byte-domain-oracle /path/to/profile-oracle
```

The complete `--profiles-oracle` path includes the byte extension after the
existing capture matrices. The [pinned runner](../tools/GnuNewlineConformance/run-pinned.sh)
therefore executes it against included Gnulib at
`fb7312fa8d3df29f0ca0678f669b9a5b88a078ec`. The nineteen GNU corpora and
supplemental matrices total 9,935,891 observations, plus thirteen macro checks.
General locale/collation and Unicode case-folding parity remain outside this
bounded C-locale native qualification.
