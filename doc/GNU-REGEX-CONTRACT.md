# GNU regular-expression contract

The [conformance matrix](POSIX-GNU-CONFORMANCE-MATRIX.md) consolidates current
implementation status, accepted deviations, unsupported/deferred features and
qualification boundaries across the strict and GNU provider families.

The first-class GNU API consists of `IGnuRegularExpressionProvider`,
`GnuRegularExpressionProvider`, `GnuRegexOptions` and `GnuRegexProfiles` in
`Icod.Expressions.Gnu`. It supplies reusable language configuration through
public immutable options. The [profile inventory](GNU-PREDEFINED-PROFILES.md)
and [syntax-bit matrix](GNU-SYNTAX-BIT-MATRIX.md) identify the exact pinned
Gnulib definitions, evidence and bounds.

```csharp
using Icod.Expressions.Gnu;

var options = GnuRegexProfiles.Grep with { IgnoreCase = true };
var compiled = GnuRegularExpressionProvider.Default.Compile("alpha\nbeta", options);
var result = compiled.Expression!.Match("BETA");
```

Null options and `new GnuRegexOptions()` select the pinned PosixBasic
configuration. Every language flag has a definite boolean value; profile
copies use `with` to select independent policies. The shared profile instances
and their aliases are immutable. Altering a copy does not alter a canonical
value. `GnulibRevision` identifies the revision of the canonical definitions.
No C bitmask, mutable process-wide syntax state or native regex ABI is public.

## Language and selection

The options expose all 23 required semantic controls from the pinned audit.
Operator recognition precedes context policy. Leading rejection precedes
literal/skipped-operator selection; invalid-duplicate rejection applies to
leading intervals and star/interval tokens after another repetition. Explicit
malformed-interval policy, delimiter spellings, named classes, GNU operators,
numeric references, case comparison, ranges, dot/NUL/separator behavior and
capture-result suppression remain independently selectable.

When numeric references are enabled, each alternative can refer to groups
closed before the alternation or earlier in that same branch. A reference to
a group defined only in a sibling branch produces `InvalidBackReference` at
the backslash. After the alternation, groups from all its branches are
[available for reference](GNU-BACKREFERENCE-CONTROL.md) under their original numbers.

Matching chooses the earliest eligible start and longest successful whole
span there. Equal-span GNU capture ordering remains the existing engine's
ordering. Groups continue to participate in references and matching when
`SuppressCaptures` is true; only returned numbered captures are omitted.
Whole-match values and compiled capture counts remain available.
For [folded Turkish line searches](GNU-LOCALE-EXECUTION.md#turkish-leftmost-selection)
the named-locale provider preserves the earliest eligible match
even where both native builds skip a position that succeeds exactly.
Case projection never changes the returned source offsets or values.
The [repeated-capture cases](GNU-BACKREFERENCE-CONTROL.md#backreferences-to-repeated-captures)
show how GNU resolves a reference after a required interval, including the
`RE_NO_SUB` difference for `\(a*\)\{2\}\1`.
`RE_NO_POSIX_BACKTRACKING` stays deferred and has no public option.

Gnulib names such as PosixBasic and PosixExtended denote GNU configurations.
They differ from the separately selected strict BRE/ERE contracts. For example,
PosixBasic enables escaped plus/question-mark operators, while the strict BRE
provider selects their literal implementation-defined meanings. PosixExtended
accepts numeric references, which strict ERE rejects. Profiles named Grep, Awk,
Ed or Sed do not implement complete applications. Consumers own record splitting,
empty-match advancement, iteration, replacement and command diagnostics.

## Character, input and operational policies

The [word and boundary qualification](GNU-WORD-BOUNDARIES.md) covers GNU
classes/assertions, disabled literal spellings and UTF-8 search coordinates.
The original spelling and syntax options determine whether an escape is
an operator. A quoted literal then uses the same case comparison as an
unquoted literal. This also applies to the four [named language
profiles](GNU-LOCALE-QUOTED.md). For example, folded `\ſ` (long s)
remains a literal even when its uppercase mapping is the letter in `\S`.

The [full byte-domain qualification](BYTE-DOMAIN-QUALIFICATION.md) checks all
256 raw byte values across every canonical profile, including NUL, high bytes,
captures and numeric references. Native C-locale byte observations remain
separate from UTF-8 decoding and managed scalar behavior.

The default provider uses invariant C-locale classification and comparison.
Its behavior does not follow changes to current culture. A constructor accepts
an explicit `IRegularExpressionCharacterClassProvider`; broader Unicode/culture
policies remain managed choices with their own qualification scope.

The distinct [locale factory](LOCALE-PROFILES.md#provider-selection-and-compatibility)
`ForLocale(Profiles.C)` preserves the C contract. The four current language
profiles select pinned case, class and [bracket policies](GNU-LOCALE-BRACKETS.md)
without changing the syntax options. [GNU C.UTF-8](GNU-C-UTF8.md) shares
their directed case policy and uses single-byte collation for endpoints
and names. The factory rejects the earlier strict-only `c-utf8-v1` and
scalar-only `scalar-v1` IDs with `NotSupportedException`. The
[locale plan](LOCALE-SUPPORT-PLAN.md) distinguishes glibc collation
results from observations on the included Gnulib build.

`NewlineAnchors` supplies additional boundaries at the selected separator.
Dot and negated brackets retain independent flags. `LineSeparator` defaults to
LF; custom separators, including NUL, are managed policy beyond the native
profile corpus. Pattern LF alternation remains a separate syntax control.
With UTF-8 `PreserveBytes`, a [preserved malformed byte](INPUT-DECODING.md#preserved-bytes-and-line-separators)
never creates a line boundary or triggers separator exclusion for dot or
negated brackets. A valid encoding of the selected scalar still does.

Compiled expressions retain the existing string, raw-byte, UTF-8, prepared-input
and async surfaces. String positions use original UTF-16 indices; byte positions
and values refer to authoritative source bytes. GNU patterns and subjects can
contain NUL. Native profile qualification therefore uses explicit lengths rather
than C-string termination. Invalid-input handling, ownership and boundaries
retain the [input contract](INPUT-DECODING.md).

Nesting and work limits, cancellation and controlled diagnostics retain the
existing GNU operational contract. `MaximumMatchStates = Int32.MaxValue`
keeps the practically unlimited path. Finite limits use the existing counters;
input decoding/preparation is outside that matching budget. The exhaustive
matcher does not provide general linear-time or bounded-memory guarantees.
Async methods perform the same CPU work without thread-pool offloading.
Concurrent searches and immutable option copies keep independent state.

## Implementation and qualification boundary

The [cross-profile capture qualification](GNU-PROFILE-CAPTURES.md) covers
repeated intervals and references across all eleven canonical configurations
that enable them, with separate native and managed enclosing-register results.
Awk and PosixMinimalExtended retain their literal-digit controls.

The new provider fully specifies the shared compiler's existing independent
controls. Its internal basic-syntax carrier supplies no profile decisions;
explicit flags select every spelling and context. This avoids legacy Emacs
provider coercions when callers compose options, including dot/NUL overrides.
The existing providers and compatibility presets retain their defaults.

The addition changes no original production source blob, matcher, selector or
frozen fixture. The historical API, 214 frozen cases,
44-case extraction fixture and frozen native runner stay pinned. Four added
public types are recorded in the current API snapshot. Package-only consumers
compile all thirteen names on .NET 8, 9 and 10.

Exact macro composition and bounded ASCII C-locale language observations are
qualified separately. Native observations are evidence for their selected cases,
not proof of complete GNU/POSIX, locale, Unicode or consumer compatibility.
Known engine/native differences and broader qualification limits remain in the
existing [bracket](POSIX-BRACKETS.md), [capture](POSIX-CAPTURES.md) and
[provider](POSIX-PROVIDERS.md) records. The strict POSIX suites separately
qualify [malformed syntax](POSIX-DIAGNOSTICS.md) and
[mixed repetitions](POSIX-SHORTEST.md#mixed-repetitions). Qualification
of raw bytes and managed UTF-8/scalar behavior has its own generated evidence
in the [consolidated matrix](POSIX-GNU-CONFORMANCE-MATRIX.md). The
[GNU UTF-8 comparisons](POSIX-GNU-CONFORMANCE-MATRIX.md#gnu-utf-8-comparisons)
cover C.UTF-8 and the four pinned language profiles. They keep glibc
and included Gnulib observations separate. Their results are specific to
the tested patterns, inputs and locale data.
