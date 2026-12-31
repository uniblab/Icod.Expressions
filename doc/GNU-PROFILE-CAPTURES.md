# Repeated captures across GNU profiles

Repeated captures and interval backreferences are qualified through every
canonical profile that enables both features. This extends the deeper
PosixBasic comparisons to GNU ERE spellings and the other applicable profiles,
including aliases as separate named configurations.

| Profiles | Groups and intervals | Numeric references | Alternation |
| --- | --- | --- | --- |
| Emacs, Grep, Ed, Sed, PosixBasic | Escaped | Enabled | Escaped bar |
| PosixMinimalBasic | Escaped | Enabled | Disabled |
| GnuAwk, PosixAwk, Egrep, PosixEgrep, PosixExtended | Bare | Enabled | Bare bar |
| Awk | Bare groups, literal interval braces | Literal digits | Bare bar |
| PosixMinimalExtended | Bare | Literal digits | Bare bar |

These are GNU macro configurations. In particular, GNU PosixExtended accepts
numeric backreferences. This does not add backreferences to strict POSIX ERE,
or claim that a profile emulates its namesake utility.

## Independent result contracts

The [fixture table](../tests/Gnu/GnuProfileCaptureCases.cs) gives explicit BRE
and ERE spellings for twenty cases. Each has separate manually specified
managed, raw native and native-suppression expectations. Eleven profiles run
every case with suppression off and on. Two alternating-body cases run through
the ten profiles that enable alternation. Nine syntax controls qualify literal
digits, literal interval braces and the literal bar in PosixMinimalBasic.

The cases cover fixed, bounded and unbounded intervals, required empty copies,
nonnullable groups, consecutive and separated references, consuming suffixes,
later-group nonparticipation, repeated aliases, enclosing groups, nested
enclosing groups, case folding, no-match results and nonzero exact starts.

For `^((a*b*){2,}\2)$` on `baba`, GNU ERE profiles return managed group spans
`[0,4)` and `[1,3)`. Pinned Gnulib reports `(0,-1)` for each raw register.
The corresponding escaped spelling has the same separately recorded contracts.
At a nonzero start the raw register pairs can be reversed. Native comparisons
retain those pairs exactly, following the approved
[complete-span normalization policy](GNU-CAPTURE-RESULTS.md#complete-span-normalization).
They never repair native bounds to create a managed expectation.

Native `RE_NO_SUB` also has its own expected whole matches. For `(a*){2}\1`
on `aaa`, ordinary native and managed matching report no match. Native
suppression reports `[0,0)`, while managed suppression preserves no match.
The qualification preserves both observations.

## Managed and native evidence

The [managed suite](../tests/Gnu/GnuProfileCaptureTests.cs) contributes 272
outcomes. The 220 ordinary profile/case pairs, twenty alternation pairs and
nine syntax controls check suppression off and on through ordinary/prepared,
synchronous/asynchronous string, raw-byte and UTF-8 paths. Captures are checked
for complete bounds, exact original source values and distinct empty/absent
participation. Eleven further tests check supplementary-scalar UTF-16 and
UTF-8 offsets. Eleven check work limits, cancellation and concurrent reuse.
An inventory test accounts for all thirteen named profiles and their feature
boundaries.

The [native runner](../tools/GnuNewlineConformance/Program.cs) verifies 498 raw
observations against the literal fixtures and their independent managed
expectations. It also compares 28,248 forward/exact-start searches across the
eleven reference-enabled profiles. Each of four patterns runs on all 63 binary
subjects through length five at every caller offset, with the original subject
retained. These patterns cover one reference, consecutive references, an
overlapping `a*` prefix and a later captured group with its own reference.
Every returned numbered register is compared. Enclosing-register normalization
cases use the separate literal fixtures instead of this parity matrix.

`--profile-captures-oracle` runs this extension alone. `--profiles-oracle`
includes it after the existing canonical-profile qualification, so the
[pinned wrapper](../tools/GnuNewlineConformance/run-pinned.sh) executes it in CI
against included Gnulib at `fb7312fa8d3df29f0ca0678f669b9a5b88a078ec`.

## Repeated-group searches

The [additional tests](../tests/Gnu/GnuRepeatedSpanTests.cs) contribute 40
managed outcomes. Five shared cases run in each of the eleven profiles with
numeric references. The 55 native comparisons check the whole match and every
register. The managed tests also check suppression, prepared inputs, original
source offsets, cancellation and finite state limits.

The same runner generates two C-locale matrices for GNU `PosixExtended`.
Each uses 21 group bodies and seven suffixes, including no suffix, literals,
repetitions, direct references, a literal before or after a reference and a
reference to the inner group. Bodies without group 2 omit the last form.
Each valid pattern searches all 127 strings over `a` and `b` of length zero
through six, starting at offset zero with captures enabled.

| Repetitions | Patterns | Searches | All registers agree | Incomplete native registers |
| --- | ---: | ---: | ---: | ---: |
| `*`, `+`, `?`, `{2}`, `{1,2}`, `{2,3}`, `{2,}` | 966 | 122,682 | 122,140 | 542 |
| `{0,2}`, `{0,3}`, `{1,3}`, `{2,4}` | 552 | 70,104 | 70,104 | 0 |

All 192,786 searches must agree on acceptance and both whole-match boundaries.
The runner also compares every numbered register directly in 192,244 of
those searches, including the distinction between absent and empty captures.
The [remaining 542 cases](../tests/Gnu/GnuIncompleteRegisterCases.cs) cover
14 patterns. Each has a raw register with a start but no end. The runner
checks both the exact native array and a separately specified managed array.
A new difference, an unused fixture or a changed result fails verification.
These comparisons reuse the same searches and add no observations to the total.

The [register tests](../tests/Gnu/GnuRepeatedRegisterTests.cs) add 32 managed
outcomes. They check all 542 cases across the input surfaces, eleven profile
spellings, later captures, concurrent searches and work limits.

The [original inventory](POSIX-GNU-CONFORMANCE-MATRIX.md#qualification-boundaries-and-inventory)
covered 9,743,050 native observations. The new 192,841 comparisons bring the
C-locale total to 9,935,891 plus thirteen macro-composition checks.

### Which iteration supplies the capture?

For a GNU `PosixExtended` search on `aaa`, each of the following patterns
matches `[0,3)`. The first capture depends on how the interval ends.

| Pattern | Group 1 | Reason |
| --- | --- | --- |
| `(a*){2}` | `[3,3)` | The second required copy closes empty. |
| `(a*){2,3}` | `[0,3)` | An empty optional copy restores the last consuming capture. |
| `(a*){2,}` | `[0,3)` | The unbounded tail also restores that capture. |
| `(a*){2,4}` | `[3,3)` | The final duplicate has an ordinary close and can report an empty capture. |

When a reference follows the interval, the span used to match more input
can differ from the register returned to the caller. For example, `(a?)*\1`
on `aa` matches both characters and reports group 1 at `[1,2)`. The final
empty iteration lets the reference match empty, while the register retains
the second `a`. See [complete-span normalization](GNU-CAPTURE-RESULTS.md#complete-span-normalization)
for how incomplete native results are handled.

## Bounds

This is bounded ASCII C-locale native qualification. The managed source-value
tests additionally exercise literal supplementary scalars and UTF-8 decoding.
They do not establish general GNU locale, collation or Unicode case-folding
parity. Strict POSIX selection keeps its independent
[capture qualification](POSIX-CAPTURE-RESULTS.md). Broader pattern families and
longer cross-profile searches remain possible follow-up work.
