# Independent GNU named-character-class recognition

`RegularExpressionOptions.RecognizeCharacterClasses` exposes Gnulib's
`RE_CHAR_CLASSES` control for Basic, Extended and Emacs. It defaults to true
in ordinary options and every existing compatibility preset. Disabling it
removes POSIX named-class syntax inside brackets; ordinary bracket parsing,
ranges, collating/equivalence constructs and GNU class escapes remain available.
Strict POSIX providers keep required named classes and do not expose this switch.

```csharp
var expression = GnuExtendedRegularExpressionProvider.Default.Compile("[[:alpha:]]", new() {
    RecognizeCharacterClasses = false
}).Expression!;
var result = expression.Match("a]"); // Whole value is "a]".
```

With recognition enabled, the same pattern matches one alphabetic unit.
When disabled, the first closing bracket ends the ordinary list, and the
remaining `]` is a literal outside it. The list contains the characters of
`[:alpha:`. The option does not quote the whole pattern or merely reject
class syntax. For example, the final `*` in `[[:alpha:]]*` repeats that
literal `]` when recognition is disabled. Grouping still controls repetition
scope, capture contents and references in the ordinary way.

Unsupported, empty or uppercase class names retain their normal diagnostics
when recognition is enabled. When disabled, their characters become ordinary
members and class-name validation is bypassed. Missing delimiters can likewise
become valid ordinary brackets. Diagnostics for other malformed syntax still
apply. Original pattern text and UTF-16 diagnostic positions are preserved.

Only `[:name:]` recognition changes. `[.element.]`, `[=element=]`, ordinary
ranges and GNU `\w`/`\W`/`\s`/`\S` keep their meanings. Bracket backslash
quoting acts first; a quoted opening bracket does not begin a named class.
Case comparison, line policies, pattern LF alternation, other syntax controls
and capture suppression remain independent. The option does not disable the
character provider globally: disabled class-like text avoids named-class
validation/matching queries, while literals, ranges and GNU escapes retain
their applicable provider operations.

## Evidence and preservation

The [corpus](../tests/Gnu/character-class-recognition.jsonl) specifies 216
independent ASCII C-locale observations: thirty-six scenarios through three
providers with recognition off/on. It covers all twelve standard classes,
ordinary members and closing brackets, negation, captures, prefix retries,
suffix/group repetition, references, collation/equivalence, ranges, GNU escapes,
suppression and diagnostics. Eighteen rows are compile errors with their original
positions. `expected: null` denotes a classified compile error; `expected: []`
denotes successful no-match. Other rows contain half-open whole/capture spans.
Successful compilations check original pattern text and capture metadata.

The 269 additional outcomes include three regressions that fail with the new
option ignored. Independent membership checks cover every ASCII unit for all
twelve classes, both recognition values and both case modes. Disabled-class
searches are independently enumerated over all 127 subjects through length six
at every search offset, with and without a required start match. Other checks
cover bracket quoting, collation/GNU escape independence, syntax/capture
composition, original UTF-16/UTF-8 source values and coordinates, provider queries,
diagnostics, cancellation, concurrent copies and strict-provider controls.
Equivalent explicit literal sets are compared at every finite work budget from
1 through 64, requiring failures and successes. Twenty malformed-fixture
mutations are rejected. The full suite requires 10,120 passing outcomes per
runtime, with fresh package consumers on all three runtimes.

The [native harness](../tools/GnuNewlineConformance/oracle.c) adds an optional
final `0`/`1` argument after the negated-bracket override to clear/set
`RE_CHAR_CLASSES`. Previous argument forms retain their meanings, including
dot/bracket overrides and actual suppression checks. The
[runner](../tools/GnuNewlineConformance/Program.cs) adds `--classes-oracle`.
The [pinned wrapper](../tools/GnuNewlineConformance/run-pinned.sh) reuses one
included Gnulib build for all nineteen GNU corpora, totaling 6,474 observations.
Local qualification uses glibc; CI verifies included Gnulib at
`fb7312fa8d3df29f0ca0678f669b9a5b88a078ec` with revision and link-symbol checks.

Only the common options record and bracket-element parser change in production.
The current API snapshot adds one default-true property; two existing correction
entries receive reviewed hashes and reasons. The ledger remains ten entries
with 25 original blobs unchanged. Historical 35-source/API records, 214 frozen
tests, exact 44-case parity fixture and frozen native runner stay pinned.
Prefix analysis stays conservative at brackets; matching, capture selection
and work charging are unchanged. This closes the third of the thirteen
originally partial controls in the
[A02 ledger](https://github.com/uniblab/Icod.CommandFramework/blob/456f543f40a75503af250e0eb4efbdd845e62c56/doc/Icod.Expressions-A02-GNU-Syntax-Bit-Matrix.md).

This is bounded ASCII C-locale qualification. Unicode source-coordinate and
literal-member checks are managed policy, not native locale parity. The
[native anchor-mode bounds](GNU-CONTEXT-INDEPENDENT-ANCHORS.md) still apply.
Changed native observations fail for review. The [canonical profiles](GNU-PREDEFINED-PROFILES.md) now have bounded native qualification; first-success selection stays deferred.
Broader locale, Unicode case folding, mixed shortest/greedy nesting and further
error qualification remain separate work.

Primary sources: pinned [syntax definitions](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regex.h)
and [bracket tokenization](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regcomp.c).
