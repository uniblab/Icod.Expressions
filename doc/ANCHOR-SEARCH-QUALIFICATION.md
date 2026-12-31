# Line anchors, search starts and source coordinates

The [anchor-search suite](../tests/Conformance/AnchorSearchTests.cs) extends the
[execution-flag contract](POSIX-EXECUTION.md) to every search start in a bounded
set of complete subjects. The [independent model](../tests/Conformance/AnchorSearchCases.cs)
uses explicit single-atom languages and line-boundary predicates. It does not
obtain expectations from the parser, matcher, character provider or native output.

The thirteen patterns capture beginning/end assertions, empty lines, and a
single dot, literal `a` or negated `[^a]` beside either or both anchors. A
`[$^]` control keeps both anchor characters literal inside a bracket expression.
Groups use each profile's BRE or ERE spelling. Empty successful captures have
equal start/end offsets and remain participating captures.

## Independent line-boundary rules

| Assertion | Outer subject boundary | Internal boundary when line anchors are enabled |
| --- | --- | --- |
| `^` | Position zero, unless `NotBeginningOfLine` | Immediately after the configured separator |
| `$` | Subject length, unless `NotEndOfLine` | Immediately before the configured separator |

All four execution-flag combinations apply independently. The internal rule
continues to apply at the subject's start/end when a separator supplies that
boundary, even if the corresponding outer boundary is suppressed. Both
assertions can succeed on an empty line. A starting offset selects attempted
positions in the complete subject; it supplies no new beginning/end context.
`RequireMatchAtStart` restricts that set to one position. These are the
[Issue 8 execution rules](https://pubs.opengroup.org/onlinepubs/9799919799/functions/regcomp.html)
plus the library's separate search-positioning policy.

GNU `NewlineAnchors` controls these boundary rules independently of each
canonical profile's dot and negated-bracket policies. Strict `NewLineSensitive`
also excludes LF from dot and negated brackets. Dot's NUL policy remains
separate in both APIs. CR has no special line-boundary meaning with LF selected.

## Pinned GNU observations

All thirteen canonical profiles, including aliases, check fourteen raw-byte
subjects. These include empty and single-character subjects, leading/trailing
and adjacent LF, CRLF, mixed-case lines, literal anchor characters, embedded
NUL and high bytes. There are 56 possible starts across these subjects,
including every subject's end.

Each profile/pattern checks line anchors off/on, folding off/on and capture
suppression off/on. All four execution flags and both forward/exact searches
run at every start. This gives **605,696 observations**, each requiring native
and managed spans to agree with the independent model. There are no newly
classified differences in this matrix.

The [native adapter](../tools/GnuNewlineConformance/profile-oracle.c) adds
`--execution-matrix`. It compiles once for a comma-separated list of
hex-encoded subjects, including empty ones, sets real `not_bol`/`not_eol`
fields, and invokes length-based `re_search`/`re_match` on the complete subject.
Output order is subject, flag pair, start, then forward/exact. The previous
single-search, all-starts and byte-template protocols retain their behavior.

The included regex implementation is pinned Gnulib
`fb7312fa8d3df29f0ca0678f669b9a5b88a078ec`, under the native C locale.
Embedded NUL reaches that length-based API. This does not make NUL-containing
subjects portable through C-string-based POSIX `regexec`.

## Strict and managed source qualification

Both strict grammars under `Locale.C` and `Locale.CUtf8` independently check
all thirteen patterns and fourteen raw-byte subjects. A separate supplied
Unicode subject includes a supplementary scalar, `é`, an actual U+F00FF
scalar, LF, CR, NUL and ASCII letters. Handwritten unit and UTF-16/UTF-8
boundary arrays qualify every source offset, including invalid offsets inside
encoded scalars. A malformed UTF-8 subject checks both preserved opaque bytes
and replacement decoding. Neither policy changes the original capture slices.

All byte subjects are slices surrounded by LF outside the supplied memory.
Those surrounding bytes supply no context. Ordinary/prepared byte searches,
sync/async searches and ordinary/prepared strings must return the specified
whole and numbered spans and original values. Suppression removes returned
captures while retaining whole spans and the compiled group count.

All thirteen GNU profiles also check managed separators NUL and U+1F600.
These checks distinguish physical LF from the selected separator, retain
independent dot/NUL policies, and verify scalar widths through strings and
UTF-8. Custom separators, malformed input, string/source-byte offsets and
strict locale behavior are managed qualification; the native matrix uses LF
and raw C-locale bytes only.

## Inventory and reproduction

The extension adds 469 managed outcomes: one inventory check, 338 canonical
profile/pattern/line-mode cases, 104 strict dialect/locale/pattern/line-mode
cases and 26 profile/custom-separator cases. Folding, suppression, flags,
subjects, starts and API routes are verified inside these outcomes.
See the [current test requirements](../tests/README.md#current-test-requirements).

```sh
dotnet test tests/Icod.Expressions.Tests.csproj -c Staging -f net10.0 \
  --filter FullyQualifiedName~AnchorSearchTests
dotnet run --project tools/GnuNewlineConformance -c Staging -- \
  --anchor-search-oracle /path/to/profile-oracle
```

The complete `--profiles-oracle` path and the
[pinned runner](../tools/GnuNewlineConformance/run-pinned.sh) include this
extension. The nineteen GNU corpora and supplemental matrices now total
9,935,891 native observations, plus thirteen macro-composition checks.
The existing [quoted-lowercase case-folding differences](GNU-WORD-BOUNDARIES.md)
remain separately classified. This bounded matrix does not settle general
locale/collation or all ambiguous capture/repetition combinations.
