# Strict POSIX providers

The [conformance matrix](POSIX-GNU-CONFORMANCE-MATRIX.md) consolidates the
implemented milestone, accepted policies, unsupported/deferred features and
qualification boundaries for these providers and the separate GNU targets.

Select `Icod.Expressions.Bre.Provider` for basic regular expressions and
`Icod.Expressions.Ere.Provider` for extended regular expressions. Both
implement `IPosixRegularExpressionProvider` from `Icod.Expressions.Posix`.
Use `Default` for a shared stateless provider or construct an instance.

When using both dialects, qualify `Provider` with the namespace. Importing
both namespaces and writing `Provider` alone is ambiguous.

```csharp
using Icod.Expressions.Posix;
using Bre = Icod.Expressions.Bre;
using Ere = Icod.Expressions.Ere;

var options = new PosixRegularExpressionOptions { IgnoreCase = true };
var basic = Bre.Provider.Default.Compile( @"\(ab\)\1", options );
var extended = await Ere.Provider.Default.CompileAsync( "(ab)+", options );
var pair = basic.Expression!.Match( "abAB" );       // "abAB"
var run = extended.Expression!.Match( "abABab" );   // "abABab"
```

## Compatibility

Version `0.1.0-alpha.4` introduces the short names. The two original classes
retain their public constructors, typed `Default` properties and both compile
methods. They delegate to the corresponding provider below.

| Original name in alpha.3 | Preferred name |
|---|---|
| `Icod.Expressions.Bre.PosixBreRegularExpressionProvider` | `Icod.Expressions.Bre.Provider` |
| `Icod.Expressions.Ere.PosixEreRegularExpressionProvider` | `Icod.Expressions.Ere.Provider` |

The two names for each grammar refer to distinct sealed types. Use
`IPosixRegularExpressionProvider` for code that accepts either one.
Both use the same strict compiler and options. The GNU profiles
`PosixBasic` and `PosixExtended` retain their separate GNU grammar rules.

## Options and matching

The public options are `Locale`, `LocaleProfile`, `IgnoreCase`, `NewLineSensitive`, `SuppressCaptures`,
`Minimal`, `MaximumNestingDepth` and `MaximumMatchStates`. The default is
`Locale.C`. Pass `Locale.CUtf8` to opt in to the [C.UTF-8 tables](POSIX-C-UTF8.md)
for classes, case and collation. The setting belongs to the compiled pattern.
Byte decoding remains a match-time choice. The line separator is LF.
An explicit [immutable profile](LOCALE-PROFILES.md#provider-selection-and-compatibility)
overrides the validated enum fallback. C and C.UTF-8 retain their existing
rules. The four current language profiles use pinned [locale collation](LOCALE-COLLATION.md)
and [variable-width matching](LOCALE-MATCHING.md). Earlier `scalar-v1`
IDs throw `NotSupportedException` before parsing.
GNU presets, syntax selection, custom
separators, permissive repetitions and reversed ranges are absent from these
options. Both compile methods accept cancellation. Returned expressions retain
the common string, byte, prepared-input, async and source-coordinate APIs.
Configured finite work limits charge every attempted search start, including
failed literal attempts. See the [work-limit contract](POSIX-WORK-LIMITS.md)
for budget boundaries, input units and managed operational policies.
Per-search `NotBeginningOfLine` and `NotEndOfLine` flags suppress only the
corresponding outer subject boundary. Internal LF boundaries remain available
under `NewLineSensitive`. See the [execution contract](POSIX-EXECUTION.md).
The [anchor-search extension](ANCHOR-SEARCH-QUALIFICATION.md) checks every
source start and all four boundary-flag combinations in its bounded subjects.

`SuppressCaptures` supplies the result policy corresponding to `REG_NOSUB`.
It defaults to false. When enabled, returned `Captures` collections are empty;
whole-match values and source offsets remain available and compiled `CaptureCount`
still reports the pattern's group count. Groups continue to participate in BRE
backreferences, POSIX selection and shortest/`Minimal` matching. See the
[capture-result contract](POSIX-CAPTURE-RESULTS.md) for the managed/native
interface distinction and portable native checks.

## Grammar and anchor behavior

ERE caret and dollar act as anchors at every unescaped position outside a
bracket expression. All 40 anchor fixtures now pass the POSIX column through
the new providers. The old GNU providers continue to pass their separate
column, including the four recorded differences.

BRE uses escaped groups, numeric backreferences and escaped intervals. Bare
parentheses, vertical bar, plus and question mark stay literal. The optional
BRE behavior of recognizing anchors just inside groups is enabled and tested.
ERE uses unescaped operators and rejects numeric backreferences. An unmatched
ERE closing parenthesis is literal under the context rule in section 9.4.3.
Both providers reject GNU word/space/subject escapes. BRE `\]` matches a
literal closing bracket. For Issue 8's implementation-defined BRE `\+`, `\?`
and `\|`, the strict provider chooses literal meanings. The GNU provider
retains its operator profile. See [brackets and quoting](POSIX-BRACKETS.md).

The strict rejection policy also diagnoses empty expressions and
alternatives, unsupported ordinary-character
escapes, missing interval lower bounds and malformed interval text. Some of
these cases are undefined or unspecified by POSIX. Their rejection is a library
policy, separate from the standard's required errors. `UnsupportedSyntax`
identifies those unsupported constructs. Existing diagnostics handle invalid
backreferences, intervals, classes, ranges and groups. The interval bound is
32,767. NUL and malformed UTF-16 patterns are diagnosed without rewriting
the pattern or its UTF-16 diagnostic positions.

Issue 8 shortest ERE forms such as `a*?`, `a+?`, `a??` and `a{1,2}?` are
supported. `Minimal` enables the ERE-only `REG_MINIMAL` policy and reverses
the modifier's effect. Further adjacent duplication symbols are diagnosed.
See the [shortest repetition guide](POSIX-SHORTEST.md) for selection, native
checks and the managed policy for ambiguous mixed nesting.

## Evidence and remaining qualification

The first qualification covers ASCII in the C locale. The 40 shared fixtures
exercise both the POSIX and GNU providers through strings, raw bytes, UTF-8 and
prepared inputs. Additional tests cover portable grammar, rejected extensions,
limits, cancellation, source positions and Unicode coordinate preservation.
The independent C oracle verifies the POSIX anchor expectations. Package-only
consumers compile and exercise both new providers on all three runtimes.

The [capture corpus](POSIX-CAPTURES.md) adds 49 greedy capture-selection and
repeated-group fixtures. The strict providers rank parse histories and clear
nested registers when their parent repeats. GNU ordering remains separately
covered. Tests also cover finite work limits, empty repetitions, concurrency
and source coordinates. Native capture observations have their own column
because some glibc results differ from POSIX.

The shortest corpus adds 141 fixtures and 168 test outcomes, with 16 further
checks for [mixed repetitions](POSIX-SHORTEST.md#mixed-repetitions). The bracket/quoting
corpus adds 135 classified fixtures and 327 outcomes, including strict
C-locale range case closure and required diagnostics. This remains a
bounded qualification. The [grammar corpus](POSIX-GRAMMAR.md) adds 127 fixtures
and 273 outcomes for intervals, references, contextual syntax and classified
errors. The [diagnostic matrix](POSIX-DIAGNOSTICS.md) adds 189 classified fixtures
and 447 outcomes for malformed patterns, compile flags, original error positions
and selected diagnostic precedence. Both corpora qualify the existing engine.
The [C-locale checks](POSIX-C-LOCALE.md) add 36 generated outcomes and a
release runner covering all non-NUL ASCII range endpoints and 1,152 pairs of
two-group patterns. The listed cases define the extent of this qualification.
Non-ASCII matching uses the existing managed scalar and byte policies.
The separate [C.UTF-8 qualification](POSIX-C-UTF8.md) has 156 managed outcomes
and compares 100 whole-match and 26 numbered-capture cases with glibc.
C and C.UTF-8 both retain single-scalar collating names.

The four [language profiles](LOCALE-PROFILES.md) add [multi-scalar
collating elements](LOCALE-MATCHING.md). Their [selection tests](LOCALE-QUALIFICATION.md)
independently check overlapping elements, captures, backreferences and
work limits. The [package checks](LOCALE-PACKAGE.md) cover all six current
profiles and the earlier identifiers.

The [case-folding corpus](POSIX-CASE-FOLDING.md) adds 98 paired C-locale
fixtures and 279 outcomes for literals, captures and BRE references. It checks
original source values and keeps five native differences separately classified.
The [supported locale boundary](POSIX-CASE-FOLDING.md#supported-locale-boundary)
distinguishes the portable ASCII scope from raw high-byte observations
and the managed scalar behavior beyond ASCII.

## Source and API records

The original 35-source manifest and 214-case extraction corpus remain pinned.
The [shared engine](SHARED-ENGINE.md) uses a common parser, executable nodes
and matcher. The [source ledger](Icod.Expressions-Source-Corrections.json)
tracks the current locations and hashes of the extracted files, including
those now split across multiple responsibilities. The independent
[GNU newline option](GNU-NEWLINE-ALTERNATION.md) is
outside the strict provider surface. The
[input-decoding correction](INPUT-DECODING.md) reuses one decoded subject across
ordinary prefix retries. POSIX parsing and
history ranking are opt-in.
Existing GNU matching defaults are preserved.

The current API snapshot records both provider names for each grammar, the
shared interface and options, the appended
`UnsupportedSyntax` diagnostic value, ERE `Minimal`, strict `SuppressCaptures`
and the `Locale` enum and option. The execution
extension adds four default-false properties to the two existing match-option
records. CI compares the current snapshot exactly and requires
every original public type declaration and member to remain
present. The historical API snapshot stays unchanged. API guard tests reject
removed types, removed members, changed signatures and renumbered enum values.
