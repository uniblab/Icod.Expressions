# Collating symbols and equivalence-class names

The [collating-name suite](../tests/Conformance/CollatingNameTests.cs) extends
the [bracket-domain qualification](BRACKET-DOMAIN-QUALIFICATION.md) to names
inside `[. .]` and `[= =]` constructs. The
[independent model](../tests/Conformance/CollatingNameCases.cs) treats an ASCII
C-locale name as a singleton set, extended by ASCII case matching when enabled.
Expectations do not come from the engine's parser, character provider or native
output.

## All ASCII names under pinned GNU

All 127 non-NUL ASCII names run as both a collating symbol and an equivalence
class, under all thirteen canonical profiles including aliases. Each runs with
both list polarities, case folding off/on and capture suppression off/on.
Every valid pattern has one enclosing numbered group and checks all 256 raw
input bytes, including NUL and high bytes.

This gives **6,762,496 native observations**. The included pinned Gnulib
implementation and managed matcher each agree with the independent singleton
sets and complete capture spans. There are no newly classified differences.

Names include controls, LF, DEL, backslash, hyphen and the inner delimiters
themselves. An already recognized name has its own terminator: `]`, `.` or `=`
inside the name must not prematurely close the surrounding construct.
Backslash inside an already recognized construct remains part of the name,
including in the three profiles that quote ordinary bracket-list elements.
Case matching does not rewrite the returned source value.

The [existing byte-template adapter](../tools/GnuNewlineConformance/profile-oracle.c)
uses length-based GNU APIs and preserves embedded NUL input. Patterns contain
no NUL names. The reference remains included Gnulib
`fb7312fa8d3df29f0ca0678f669b9a5b88a078ec`, linked through its replacement
regex symbols. No adapter or frozen-runner changes are needed.

The ordinary managed suite uses 21 selected ASCII names through every profile,
both constructs and both polarities. It checks all input bytes through direct
and prepared synchronous/asynchronous byte APIs. The full native runner checks
all 127 names through the managed raw-byte matcher as well. Native comparison
is bounded to the C locale and the listed raw-byte input domain.

## Strict scalar names and source values

Both strict grammars run under `Locale.C` and `Locale.CUtf8` with a 59-scalar
subject sample and its 58 non-NUL names. The sample includes ASCII edges,
Latin-1, Kelvin sign, dotted/dotless I, long S, micro sign and Greek mu, sharp S,
y-diaeresis, a supplementary scalar, U+FFFD and a real U+F00FF scalar.

These checks qualify the existing managed single-scalar name policy. Non-ASCII
names under C are outside the portable ASCII C-locale evidence. They do not
assert native C-locale acceptance. The [C.UTF-8 profile](POSIX-C-UTF8.md)
defines its scalar collation and symmetric case families independently of
native regex observations. Equivalent names remain accent-sensitive and never
name multiple scalars.

Names run with folding, newline sensitivity and suppression independently.
A supplementary prefix and literal suffix make group offsets differ from the
whole-match offsets. Strings retain UTF-16 widths; UTF-8 retains original
encoded widths, even when case partners have different lengths. Both compile
APIs must succeed and retain the compiled group count. Matching uses ordinary
and prepared routes, including async calls, with exact original capture values.

Ten pairs of collating-symbol endpoints additionally check original scalar
range order, punctuation endpoints, singletons, Latin-1 and supplementary
bounds. Reversed endpoints retain the strict rejection policy even under
folding. Accepted ranges close over the independently specified case families.
These are managed scalar-range checks, not a general native collation claim.

## Diagnostics and malformed input

Both constructs distinguish their inner opener from the outer list opener.
Tests truncate each terminator, omit the outer closer and substitute the wrong
inner delimiter. Empty, multi-scalar, combining-sequence and supplementary-plus-
ASCII names retain the chosen `UnsupportedCollatingElement` diagnostic.
All diagnostics preserve original UTF-16 offsets after a supplementary prefix
through both compile APIs.

The [strict bracket contract](POSIX-BRACKETS.md) retains the classifications:
malformed syntax has a selected rejection policy; absent multi-character
C-locale elements are invalid; equivalence-class range endpoints have
unspecified behavior and are rejected by this library. Required errors and
library diagnostic choices remain distinct. These checks do not expand the
supported collating-element representation beyond one scalar.

Separate controls compare raw byte `FF`, malformed UTF-8 `FF`, U+FFFD and the
real scalar U+F00FF. Raw mode represents U+00FF. Preserve mode retains an opaque
byte which must not match a literal or equivalent U+F00FF name. Replacement
mode compares U+FFFD, while captures still return the original one-byte source.
The real U+F00FF retains its four-byte UTF-8 representation. Sliced buffers
exclude surrounding bytes from source positions and returned values.

## Inventory and reproduction

The extension adds 157 managed outcomes: one inventory check, 104 GNU cases,
32 strict scalar-name cases, eight diagnostic cases, four range cases and eight
malformed-input cases. Each outcome checks the described generated combinations.
See the [current test requirements](../tests/README.md#current-test-requirements).

```sh
dotnet test tests/Icod.Expressions.Tests.csproj -c Release -f net10.0 \
  --filter FullyQualifiedName~CollatingNameTests
dotnet run --project tools/GnuNewlineConformance -c Release -- \
  --collating-names-oracle /path/to/profile-oracle
```

The complete `--profiles-oracle` path and
[pinned runner](../tools/GnuNewlineConformance/run-pinned.sh) include this
extension. The nineteen GNU corpora and supplemental matrices now total
9,935,891 native observations, plus thirteen macro checks. Existing classified
differences in other corpora remain separate. This bounded qualification does
not establish arbitrary bracket grammars, language-specific collation,
multi-scalar elements or general native Unicode-locale parity.
