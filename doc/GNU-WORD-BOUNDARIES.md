# GNU word classes, boundaries and quoted literals

The [word-domain qualification](../tests/Conformance/WordDomainTests.cs)
extends GNU operators from the earlier ASCII examples to all 256 raw byte
values under every canonical profile. Managed UTF-8 checks separately preserve
source coordinates, malformed-byte provenance and full-subject search context.

## Independent operator and context rules

The [expected sets and truth tables](../tests/Conformance/WordDomainCases.cs)
use numeric ASCII bounds rather than the engine's character provider.
Word characters are ASCII letters, digits and underscore. Space uses the six
C-locale whitespace characters. Valid non-ASCII UTF-8 does not opt the default
GNU provider into Unicode word or space classification.

| Escape | Enabled meaning |
| --- | --- |
| `\w`, `\W` | Word membership and its complement |
| `\s`, `\S` | C-locale space membership and its complement |
| `\b`, `\B` | Different or equal word membership on the two sides |
| `\<`, `\>` | Nonword-to-word or word-to-nonword transition |
| Escaped backtick/apostrophe | Physical subject beginning/end |

Awk and PosixAwk disable these operators and retain their literal escaped
characters. The inventory checks that classification independently of the
compiler options. Case folding and suppression run off and on.

Fifty pattern/context cases cover the four classes, each assertion at the
subject edges and beside fixed word/nonword characters, positive literal
controls for disabled operators, folded literal controls, and ordinary quoted
`q`/`Q`. Every successful match has an independently predicted whole span and
numbered capture. Dot's separate NUL/LF policies remain active around assertions.
The [batch oracle](../tools/GnuNewlineConformance/profile-oracle.c) retains
explicit source lengths, including NUL subjects.

## Pinned quoted-lowercase case-folding difference

In the pinned single-byte C-locale parser, a quoted lowercase literal can
remain lowercase while the `RE_ICASE` input path canonicalizes letters to
uppercase. The [quoted-token path](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regcomp.c#L1770-L1794)
uses `re_string_peek_byte_case` and retains that byte when no operator replaces
the character token.

For Awk and PosixAwk, `^(\w)$` with case folding finds neither `w` nor `W`.
The uppercase quoted spelling `^(\W)$` matches both as literals. An ordinary
quoted `q` has the same lowercase behavior across all thirteen profiles.
Without case folding the quoted literal matches its exact spelling.

The managed contract treats disabled operators and unknown ordinary GNU
escapes as normal literals under the selected case policy. Its existing
[literal-source regression](../tests/Gnu/GnuOperatorTests.cs) explicitly
requires folded literals to match while returning original source text.
The new tests preserve that behavior and record the pinned native results in
a separate expected column. They do not infer managed results from native
no-match observations.

Of the 665,600 raw observations, 2,108 retain this classified difference.
Every native and managed span is checked against its own expectation, with
the difference count required explicitly. This is a documented compatibility
boundary for quoted literals, rather than a change to managed case comparison.

The separate [named-locale comparison](GNU-LOCALE-QUOTED.md) applies this
decision to UTF-8 profiles. It also covers Turkish dotted and dotless I
and the native interpretation of folded long s as an operator.

## UTF-8 and search coordinates

Valid scalar tests include ASCII controls, non-ASCII letters and spaces,
supplementary scalars and the real U+F00FF private-use scalar. Ordinary and
prepared paths check source values, UTF-16 indices and original UTF-8 byte
widths. A non-ASCII letter remains nonword under the default GNU C policy.

The search matrix uses a supplied subject containing `é`, ASCII words, an
opaque `FF` byte, the real U+F00FF scalar, punctuation, NUL and LF. Handwritten
unit boundaries and ASCII membership predict the earliest match at every byte
offset, with forward and exact-start searches. Preserve and replace policies,
case folding, capture suppression and line-boundary flags compose independently.
Line flags do not turn word or physical-subject assertions into line anchors.

Offsets inside a valid multibyte encoding are rejected with
`InvalidStartByteOffset`. An opaque malformed byte and its replacement retain
their original one-byte source width. Zero-width assertions return successful
empty captures at the predicted source boundary; disabled escapes instead
capture literal source characters. Later search starts retain preceding
full-subject context.

Strict BRE and ERE, under C and C.UTF-8, independently reject all ten GNU
escapes and the two ordinary-letter quoting controls at the original UTF-16
pattern offset. Their unescaped characters remain literals. This qualification
does not add GNU operators to the strict grammars.

## Evidence and reproduction

The suite adds 1,453 managed outcomes: 1,300 byte/profile/folding cases,
thirteen scalar cases, 78 search cases, 48 strict grammar cases, thirteen
resource/cancellation/concurrent-reuse cases and one inventory check.
See the [current test requirements](../tests/README.md#current-test-requirements).

```sh
dotnet test tests/Icod.Expressions.Tests.csproj -c Staging -f net10.0 \
  --filter FullyQualifiedName~WordDomainTests
dotnet run --project tools/GnuNewlineConformance -c Staging -- \
  --word-domain-oracle /path/to/profile-oracle
```

The full `--profiles-oracle` path includes this extension. The
[pinned wrapper](../tools/GnuNewlineConformance/run-pinned.sh) runs it against
included Gnulib at `fb7312fa8d3df29f0ca0678f669b9a5b88a078ec`. The nineteen
GNU corpora and supplemental matrices now total 9,935,891 native observations
plus thirteen macro checks. Native comparison is bounded to the C-locale raw
byte matrix; the managed UTF-8 tests make no claim of general native locale,
collation or Unicode word-class parity.
