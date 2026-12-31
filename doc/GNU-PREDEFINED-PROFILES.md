# Canonical Gnulib predefined profiles

`GnuRegexProfiles` supplies all thirteen named macros, including aliases, from
`coreutils/gnulib` revision `fb7312fa8d3df29f0ca0678f669b9a5b88a078ec`,
[`lib/regex.h`](https://github.com/coreutils/gnulib/blob/fb7312fa8d3df29f0ca0678f669b9a5b88a078ec/lib/regex.h).
Use them with `GnuRegularExpressionProvider` and immutable `GnuRegexOptions`.
The [GNU contract](GNU-REGEX-CONTRACT.md) defines defaults, composition,
selection, input and operational policies. These are language configurations;
strict POSIX contracts and complete utility behavior remain separate.

## Exact inventory

The hexadecimal values below are audit evidence, not a public bitmask API.
The [manifest](../tests/Gnu/canonical-profiles.json) independently records each
macro, full set of named bits, mask, source identity and alias target.

| Managed profile | Pinned macro | Mask | Alias |
|---|---|---|---|
| Emacs | RE_SYNTAX_EMACS | `204` | |
| Awk | RE_SYNTAX_AWK | `be0cd` | |
| GnuAwk | RE_SYNTAX_GNU_AWK | `23b24d` | |
| PosixAwk | RE_SYNTAX_POSIX_AWK | `2bb2fd` | |
| Grep | RE_SYNTAX_GREP | `10a46` | |
| Egrep | RE_SYNTAX_EGREP | `23ba5c` | |
| PosixEgrep | RE_SYNTAX_POSIX_EGREP | `23ba5c` | Egrep |
| Ed | RE_SYNTAX_ED | `10102c6` | PosixBasic |
| Sed | RE_SYNTAX_SED | `10102c6` | PosixBasic |
| PosixBasic | RE_SYNTAX_POSIX_BASIC | `10102c6` | |
| PosixMinimalBasic | RE_SYNTAX_POSIX_MINIMAL_BASIC | `106c4` | |
| PosixExtended | RE_SYNTAX_POSIX_EXTENDED | `3b2fc` | |
| PosixMinimalExtended | RE_SYNTAX_POSIX_MINIMAL_EXTENDED | `3f2ec` | |

Emacs at this revision includes named classes and escaped intervals. Awk
disables intervals and numeric/GNU operators while enabling bracket quoting
and bare groups/bars. GnuAwk preserves NUL dot matches and ordinary leading
operator contexts. PosixAwk retains Extended contexts while enabling bracket
quoting, malformed-interval fallback and GNU-operator disabling. Grep/Egrep
include pattern LF alternatives; their dot/NUL and repetition contexts follow
the header rather than utility record rules. Minimal Basic disables plus,
question mark and bars; it still retains other GNU operators. Minimal Extended
disables numeric references and removes context-independent operators.

All language flags are explicitly represented, including inverse mappings for
`RE_DOT_NOT_NULL` and `RE_NO_EMPTY_RANGES`. The three aliases return the same
immutable values as their targets. Existing application-named compatibility
presets retain their historical policies; the canonical API provides the
pinned configurations for new consumer-owned compositions.

## Managed evidence

The [corpus](../tests/Gnu/canonical-profile-cases.jsonl) contains 702 ASCII
C-locale fixtures covering 54 scenarios per name, with aliases exercised
independently. The 145 compile errors include invalid references across
alternatives. The corpus covers active/inactive
operator spellings, literal and malformed intervals, leading/adjacent contexts,
groups/references, GNU operators, classes, bracket quoting, ranges, anchors,
pattern LF, dot/LF/NUL and embedded NUL patterns/subjects. Runtime case comparison,
newline-anchor and capture-result policies have explicit rows.

`expected: null` means compile failure with a managed diagnostic and original
UTF-16 position. `expected: []` means successful no-match. Other arrays carry
half-open whole/capture spans. Successful compilations preserve original text
and capture counts. The corpus validates ASCII including NUL; its native
protocol does not depend on C-string termination. Error names/positions remain
managed contracts; native observations classify compile success or failure.

Ten scenarios per name exercise [backreference scope](GNU-BACKREFERENCE-CONTROL.md)
across ordinary, nested and LF alternatives. They include references to earlier
groups, same-branch captures, missing groups and groups in completed alternatives.
The same scenarios check profiles that treat bars or escaped digits literally.

The 1,125 outcomes include 702 fixture results, thirteen exact option-to-bit
composition checks, four targeted regressions, alias identity and copy checks,
and operational qualification. Forty-three [repeated-capture cases](GNU-BACKREFERENCE-CONTROL.md#backreferences-to-repeated-captures)
and 129 [unanchored search cases](GNU-BACKREFERENCE-CONTROL.md#unanchored-search-starts)
also check managed capture suppression, as do 57 [composed interval cases](GNU-BACKREFERENCE-CONTROL.md#a-second-reference-or-an-overlapping-prefix).
Twenty-four further tests cover strict BRE,
multibyte coordinates, resource limits, cancellation, reuse and disabled references.
Independent reference and alternative checks
use all 127 binary subjects through length six and all search offsets.
Further tests cover every profile's caller overrides, source values and UTF-16/
UTF-8 coordinates, exact budgets from 1 through 64, nesting, cancellation,
concurrency, culture independence, injected character policies, custom separators
and invalid-input policies. Twenty manifest mutations and twenty-two case
mutations reject malformed or unclassified evidence.
See the [current test requirements](../tests/README.md#current-test-requirements).

## Independent native qualification

The [word-domain matrix](GNU-WORD-BOUNDARIES.md) adds 665,600 native
observations and 1,453 managed outcomes across all profiles, including a
separate classification for 2,108 quoted-lowercase case-folding observations.

The [C-locale byte matrix](BYTE-DOMAIN-QUALIFICATION.md) adds 437,248 native
observations across all thirteen profiles, covering dot, every standard class,
ranges, captures and references over the complete raw-byte domain.

The [cross-profile capture qualification](GNU-PROFILE-CAPTURES.md) extends
repeated intervals and backreferences to all eleven profiles that enable them.
It adds 272 managed outcomes, 498 raw native observations and 28,248 searches,
with separate complete-span and native-suppression expectations. The other
two profiles have explicit literal-syntax controls.
The [repeated-group supplement](GNU-PROFILE-CAPTURES.md#repeated-group-searches)
adds 72 managed outcomes, 55 cross-profile register checks and 192,786
GNU PosixExtended checks of acceptance, whole matches and numbered captures.

The [profile oracle](../tools/GnuNewlineConformance/profile-oracle.c) selects
actual named macros without clearing constituent bits. `--describe` reports
all thirteen compiled compositions; the runner compares these with the manifest.
Case comparison and suppression are separate per-call overrides, and newline
anchors use the native `newline_anchor` field. Pattern and subject arguments
are hex-encoded and decoded to buffers with explicit lengths.
`re_compile_pattern`, `re_search` and `re_match` qualify embedded NUL and
capture suppression while preserving whole spans. Register arrays and compiled
expressions are released on completion. The repeated-capture, unanchored search
and composed interval fixtures record 458 observations with and without native
`RE_NO_SUB`. The runner compares 1,764 anchored interval results, 8,988
variable-interval searches and 20,544 searches with composed patterns directly
with the managed PosixBasic profile, including every numbered capture. Longer
inputs add 5,760 offset-zero controls. At every offset, the runner compares
35,584 searches for consecutive references and 40,320 for a single reference.
Ten variable suffixes add 6,420 comparisons through length five, and the
`b*` and `b*$` suffixes add 80,640 comparisons at lengths six through ten.
Eight suffixes with later backreferences add 5,136 comparisons through length
five. The `a*\1` and `a*\1$` suffixes add 80,640 comparisons at lengths
six through ten.
Seven alternating-group bodies add 8,988 comparisons through length five.
The `a*\|b*` body adds 80,640 comparisons at lengths six through ten.
Six suffixes with a later captured group add 3,852 comparisons through length
five. The target with and without a final `$` adds 80,640 at lengths six
through ten.
Each search uses the entire subject with the requested start and range.

Sixteen [complete-span fixtures](GNU-CAPTURE-RESULTS.md#complete-span-normalization)
add 32 raw native observations with separate literal expectations for strict
POSIX and managed GNU results. Incomplete native register endpoints remain raw
in those observations. The runner checks each managed provider independently.

Local glibc headers can retain the historical zero-bit Emacs macro; local
qualification explicitly selects the pinned Emacs composition. Included-Gnulib
CI uses its actual header without that adjustment. The
[pinned wrapper](../tools/GnuNewlineConformance/run-pinned.sh) builds both
harnesses against the same included regex library and verifies source revision
and link symbols. The frozen original runner is unchanged. Its additional
checks now cover nineteen GNU corpora and supplemental matrices with 9,935,891
observations, plus thirteen independent macro-composition comparisons.
For incomplete native captures, the repeated-group matrices check separate
raw and managed expectations.
The [anchor-search matrix](ANCHOR-SEARCH-QUALIFICATION.md) adds every boundary
flag pair and forward/exact start in fourteen supplied raw-byte subjects.
The [bracket-domain matrix](BRACKET-DOMAIN-QUALIFICATION.md) adds all bytes
through quoting, nested constructs, folded ranges and profile-specific errors.
The [collating-name matrix](COLLATING-NAME-QUALIFICATION.md) checks every non-NUL
ASCII name as a symbol and equivalence class against all raw input bytes.

This establishes exact canonical compositions and bounded native case coverage
in C. The [language profiles](LOCALE-PROFILES.md) support the multi-scalar
elements declared in their pinned data. For example, `[[.ch.]]` consumes
both letters in `cs_CZ.UTF-8`. See the [GNU bracket comparisons](GNU-LOCALE-BRACKETS.md)
for the scope of that qualification. First-success selection
(`RE_NO_POSIX_BACKTRACKING`) stays deferred because no canonical macro at
this revision requires it.
