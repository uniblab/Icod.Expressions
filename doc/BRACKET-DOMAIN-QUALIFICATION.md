# Bracket quoting and ranges across the byte domain

The [bracket-domain suite](../tests/Conformance/BracketDomainTests.cs) qualifies
the canonical GNU profiles and strict providers against
[independent finite sets](../tests/Conformance/BracketDomainCases.cs).
Expectations describe literals, inclusive ranges and any following literal
`]` directly. They do not call the engine's parser, classifier or matcher, or
derive expected membership from native output.

Thirty-one bracket contents run with both polarities, giving 62 languages.
They cover leading `]`, edge `-`, `[`, caret, backslash, quoted punctuation and
ordinary characters, quoted LF, nested class/symbol/equivalence prefixes,
quoted range endpoints, mixed-case ranges and high-byte boundaries.
Every language has one enclosing numbered group.

## Profile and strict rules

| Construct | GNU profile rule | Strict BRE/ERE rule |
| --- | --- | --- |
| Backslash in a list | Quotes the next character in Awk, GnuAwk and PosixAwk; ordinary member in the other ten profiles | Ordinary member |
| `\n`, `\w`, `\1` inside a list | Quoting, when enabled, yields literal `n`, `w`, `1` | Backslash and the following character are members |
| Quoted opening bracket | Cannot begin an inner class, symbol or equivalence construct | The ordinary backslash does not disable the following construct |
| Reversed range | Emacs permits an empty range; the other twelve profiles reject it | Selected rejection policy |
| Folded range | Compare ASCII-folded endpoints, including during range-order validation | Validate the original endpoints, then close the original set over case counterparts |
| LF in a negated list | Canonical profile policy is independent of line anchors | Excluded under `NewLineSensitive` |

The [strict bracket contract](POSIX-BRACKETS.md) distinguishes required rules
from selected rejection policies. The [C.UTF-8 contract](POSIX-C-UTF8.md)
defines scalar-order ranges and symmetric case closure for that profile;
general POSIX ranges outside the POSIX locale remain unspecified.
GNU observations never replace strict-provider expectations.

Quoting changes the language's length in selected cases. For example,
`[\]]` consumes one `]` when quoting is enabled. Otherwise it consumes a
backslash from the list followed by a literal `]`. A quoted opener in
`[\[:digit:]]` similarly prevents inner-class recognition and leaves the
last `]` as a following literal. Expected group spans cover the complete
one- or two-unit language. Suppression retains whole spans and group counts.

With folding, `[A-z]`, `[Z-a]` and `[a-Z]` exercise original versus folded
endpoint order. The matrix also separates literal quoted hyphens from
backslash-based ranges. Emacs empty-range acceptance has its own membership
expectations, including the complement of an empty set.

## Pinned GNU evidence

All thirteen names, including aliases, run every language with folding off/on
and suppression off/on. The model predicts 3,224 profile/language/option
combinations: 3,032 valid patterns and 192 compile failures. Each valid
pattern checks all 256 raw bytes.

This yields **776,192 byte observations and 192 compile-error observations**,
or **776,384 new native observations**. All agree with the independent sets
and managed results; there are no newly classified differences. Native error
status is separate from the managed diagnostic code and UTF-16 position.

The [existing byte-template protocol](../tools/GnuNewlineConformance/profile-oracle.c)
compiles once and varies the input unit through `00`–`FF`, retaining a trailing
`]` where the lexical model requires it. High pattern endpoints use Latin-1
bytes for the native C-locale parser. Length-based GNU APIs retain embedded
NUL subjects; NUL input remains a managed extension relative to C-string-based
POSIX `regexec`.

The reference is included Gnulib
`fb7312fa8d3df29f0ca0678f669b9a5b88a078ec`, linked through its replacement
regex symbols. No native adapter or frozen-runner changes are required.

## Strict input and source qualification

Both grammars under `Locale.C` and `Locale.CUtf8` check all 62 languages.
All 256 raw bytes run under both folding, newline and suppression settings.
A separate 58-scalar sample includes ASCII edges, Latin-1, Kelvin sign,
dotted/dotless I, long S, micro sign and Greek mu, sharp S, y-diaeresis,
a supplementary scalar and a real U+F00FF scalar.

The high range U+0080–U+00FF checks case counterparts outside Latin-1:
Greek mu, capital sharp S and capital y-diaeresis join the folded C.UTF-8 set
while remaining outside the corresponding C set. Expected families are
specified independently of the locale data table. There is no normalization
or multi-character expansion.

String and valid UTF-8 searches use a supplementary prefix and two-byte
suffix. Whole and numbered captures retain their original values and
UTF-16/source-byte widths. Invalid range diagnostics retain UTF-16 offsets
after that prefix through both compile APIs. Raw-byte and malformed UTF-8
subjects are slices, with surrounding bytes excluded. Preserve and replacement
policies compare decoded membership and return original offending bytes in
successful captures. Ordinary/prepared and sync/async routes are checked.

## Inventory and reproduction

The extension adds 1,877 managed outcomes: one inventory check, 1,612 GNU
profile/language/folding cases, 248 strict dialect/locale/language cases,
eight exhaustive strict raw-byte cases and eight malformed-input cases.
See the [current test requirements](../tests/README.md#current-test-requirements).

```sh
dotnet test tests/Icod.Expressions.Tests.csproj -c Release -f net10.0 \
  --filter FullyQualifiedName~BracketDomainTests
dotnet run --project tools/GnuNewlineConformance -c Release -- \
  --bracket-domain-oracle /path/to/profile-oracle
```

The complete `--profiles-oracle` path and
[pinned runner](../tools/GnuNewlineConformance/run-pinned.sh) include the extension.
The nineteen GNU corpora and supplemental matrices now total 9,935,891 native
observations, plus thirteen macro checks. Existing classified differences in
other corpora remain separate. This bounded matrix does not establish arbitrary
bracket grammars, language-specific collation, multi-scalar elements or general
native Unicode-locale parity.
