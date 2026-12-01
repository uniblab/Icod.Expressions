# Package-only GNU/POSIX and internal PCRE consumer

This executable references only the Icod.Expressions NuGet package. It runs
GNU/POSIX checks, 42 byte PCRE protocols and 66 native word PCRE protocols.
It also checks observed input views, cancellation and reuse. The executable
uses managed package entry points directly.

PCRE remains experimental and internal. The explicitly named
Icod.Expressions.PackageSmoke friend is for this repository's package gate;
it is not an exported or stable PCRE API. See the
[bounded candidate contract](../../doc/PCRE-PACKAGE-CONSUMER-DESIGN.md).
The exercise and data files are also linked into tests. The packaged
executable compiles them against the candidate package itself.

The cases check raw NUL/high bytes, UTF-8/supplementary values, UCP, original
visible byte offsets, numbered/unset captures, marks, pattern ownership,
malformed UTF, start/work-limit diagnostics and the declared unsupported UTF
code-unit escape. Padded views exclude invalid outside sentinels. The observed
control checks the original buffer on that execution path; broader no-transcoding,
hostile-input and performance release gates remain open.

PR/main CI builds all three library and consumer targets and executes net10
on Windows/Linux/macOS x64/ARM64. Each job packs a fresh already-built candidate,
uses a unique local feed and an isolated empty package cache, and checks one
complete structured result. Existing main package-artifact verification and
release publication remain separate. The release workflow retains its existing
isolated sample invocation.

For a local PowerShell verification after building the solution:

```powershell
$pcreSmokeRoot = Join-Path ([IO.Path]::GetTempPath()) ('icod-pcre-smoke-' + [Guid]::NewGuid().ToString('N'))
$pcreSmokeFeed = Join-Path $pcreSmokeRoot 'feed'
$pcreSmokeCache = Join-Path $pcreSmokeRoot 'cache'
New-Item -ItemType Directory -Path $pcreSmokeFeed, $pcreSmokeCache | Out-Null
dotnet pack Icod.Expressions.csproj -c Staging --no-build --no-restore -o $pcreSmokeFeed
$env:NUGET_PACKAGES = $pcreSmokeCache
dotnet restore samples/PackageSmoke/PackageSmoke.csproj --source $pcreSmokeFeed --no-cache --force-evaluate
dotnet build samples/PackageSmoke/PackageSmoke.csproj -c Staging --no-restore
dotnet run --project samples/PackageSmoke/PackageSmoke.csproj -c Staging --no-build --no-restore -f net10.0
```

The PCRE line is:

```json
{"kind":"pcre-package-smoke","cases":42,"view":1,"cancellation":2,"failed":0}
```

Any assertion, compile/match/resource or cancellation-contract mismatch exits
with failure. The sample performs no timing assertions or dependency-version
checks. User publication/tag decisions are unchanged.

The same invocation also emits `pcre-allocation-smoke`: four anchored raw/UTF/
UCP profiles compare 1,024- and 65,536-byte original views, with eight measured
calls per size after warmup. Each row reports raw managed allocation totals.
The fixed allowance is 4,096 additional bytes per call. Byte-copy and UTF-16
conversion regression controls live in the test suite. No timing threshold is
used; controlled-host timing and wider P09 release evidence remain separate.
See [allocation contract](../../doc/PCRE-ALLOCATION-EVIDENCE-DESIGN.md) for the
current-thread counter scope, callback bounds and covered-profile limitations.

## Anchored tolerant UTF fragment storage

Six additional profiles alternate valid A and malformed FF bytes at 1,024 and
65,536 bytes. Caller anchoring covers match, miss, a late requested offset and
a zero-width match at an invalid requested byte; implicit dot-star anchoring
covers match and miss. Expected complete capture spans come from an independent
pinned native PCRE2 C preflight. The original padded input view remains authoritative.

The existing callback-only allocation probe warms each size eight times and
alternates eight measured calls. A separate pcre-fragment-allocation-smoke JSON
record carries six raw small/large totals. The shared package gate checks exact
names, input sizes, iterations and growth <=4,096 bytes per call on all six
native hosts. Preparation/compilation are excluded; match/capture checks are
included. This bounds covered anchored fragment metadata growth, without claiming
constant unanchored storage, zero total allocation or controlled-host performance.
The earlier 42+1+2 protocol and four-profile allocation records remain required.

## Internal capture metadata

Compiled patterns expose CaptureInfo with the capture count excluding group zero,
unique names in UTF-16 ordinal order, and exact ordinal name lookup returning
sorted distinct slot numbers. Duplicate names and branch-reset aliases retain
all declared slots. Unknown names return an empty list; null is an argument error.
The views are owned, read-only and stable across matches and diagnostics.
This remains an internal experimental API for the package friend consumer.

The consumer verifies 214 native-first count/name/match protocols, including
raw/UTF/UCP, caller/source options, Unicode ordering, DEFINE/recursion/assertion
captures, unset/erased groups, literal source, binary/NUL, 256 slots and 128-byte
names. It overwrites caller pattern bytes after compilation and uses padded
subject views. A fourth pcre-capture-info-smoke JSON record is required alongside
the existing protocol and both allocation records on all six native hosts.
Metadata lookup identifies slots; selecting a participating named capture remains
a separate consumer policy.

## Named captures on match results

Successful byte matches carry the compiled CaptureInfo snapshot. GetCapture(name)
returns the first participating named slot in native table order,
including participating empty captures. Null represents absent/all-unset names;
the metadata distinguishes them. Names use exact ordinal lookup; a null query
is an argument error. Returned spans use original byte coordinates and lookup
does not copy or decode subject text. This remains an internal experimental API.

The fifth pcre-named-capture-smoke result requires 976 native-first protocols,
reusing all 214 frozen metadata inputs and adding native named-substring API
selection/span/byte literals. Preserve all four earlier records. Duplicate-name
substring lookup preserves native table order, including historical2,1 in selected
branch-reset cases; canonical numeric metadata remains sorted separately. The same metadata reference is bound at both success paths;
no post-match record clone is used. The fixed result reference can increase
absolute allocation; paired-input growth allowances remain unchanged.

## Per-call match policy

One compiled pattern accepts an immutable PcreMatchPolicy value on each call.
Anchored, EndAnchored, NotEmpty, NotEmptyAtStart, NotBol and NotEol add
restrictions to compiled/source defaults. The original Match entry keeps those
defaults, and interleaved or concurrent calls retain independent policies.
Line-boundary flags affect caret/dollar, preserving absolute A/Z/z/G anchors.
Captures and marks keep their original byte coordinates, including signed K
ranges. No program clone, subject conversion or new runtime dependency is used.
This remains an internal experimental contract, without an iteration API.

The sixth pcre-match-policy-smoke record requires56 compiled definitions and
3,584 native-first protocols. Each definition reuses one compiled pattern for
all64 policies, interleaving the original entry after every call and preserving
owned pattern/metadata and padded subject-view checks. All five earlier package
records, isolated candidate feed/cache and net8/9/10 builds remain required;
actual consumer execution remains net10 only on all six native hosts.

Native match-time anchoring disables JIT. In tolerant UTF this selects fragment
entry recovery and fragment-local end anchoring; anchored failure stops before a
forward SKIP retry. The call profile can retain multiple fragments. Default calls
retain the earlier compiled/JIT-profile behavior and measured allocation bounds.
Wider malformed-input assertion/verb/start-study conformance remains open.

## Committed fragments and physical end anchors

Tolerant matching with per-call anchoring can continue to the next valid fragment
after a reached root COMMIT rejects the current fragment. Absolute z/Z anchors
still require the physical subject end, independently of fragment-local call
EndAnchored acceptance. Existing scoped cuts, work budgets, cancellation and
capture/mark ownership remain shared by the same VM.

The seventh pcre-commit-fragment-smoke result requires52 definitions and3,328
native-first policy protocols. It reuses the unchanged per-call consumer, with
one compiled pattern per definition and the original entry interleaved after
every policy. Preserve all six earlier records, isolated candidate feeds/caches,
all target builds and net10-only execution. This remains an internal bounded
contract; broader hostile-input/release conformance stays open.

## Raw 16-bit and UTF-16 package consumer

The same executable compiles literal and regex patterns from original word
memory and searches sliced subjects. The 347 word protocols include isolated
surrogates in raw mode, supplementary UTF-16 captures, NUL and high units,
unset groups, call and branch rollback, named marks, signed `\K` endpoints,
successful empty matches, no-match results and controlled compile/match errors.
Six newline cases check CRLF, ANYCRLF and ANY with original capture coordinates.
Eight grapheme cases check combining marks, emoji, raw surrogate units, regional
context, atomic CRLF consumption and greedy bounded/unbounded retries.
Eight script-run cases check supplementary scripts, ordinary/atomic retries,
decimal-set identity, directional Han transitions, raw Unknown and early acceptance.
Eight extended-class cases check Perl and opt-in UTS operators, high raw units,
supplementary scalars, UCP folding, restricted casing and CRLF search entry.
Eight mode-directive cases check source-selected UTF/UTF16, UCP without UTF,
raw surrogates, CRLF composition and original-unit compile/subject/start errors.
Eight global-policy cases check restricted and locally reset casing, lazy empty
retries, NOTEMPTY_ATSTART search positions, reset rollback, supplementary captures
and root ACCEPT under NOTEMPTY. Eight NO_JIT cases check interpreter marks,
regional-indicator retries and later search entry, reset endpoints, supplementary
captures, lexical casing resets, lazy NOTEMPTY retries, named-SKIP replay and
assertion ACCEPT with an opted-in reset. Invalid surrogate sentinels sit outside each
visible pattern and subject view. Eight NO_AUTO_POSSESS cases compare the
default automatic commit with disabled question/star/bounded retries, signed
supplementary reset endpoints, capture-group retry, scalar properties, NO_JIT
composition and explicit possessive quantifiers. Eight NO_START_OPT cases pair
optimized and disabled COMMIT, PRUNE and implicit CRLF start-class behavior,
retain explicit LF entry, and compose UTF16, NO_JIT and disabled possession.
Nine NO_DOTSTAR_ANCHOR cases distinguish default and disabled DotAll anchoring
and ordinary-dot line-start retries, NO_START_OPT/NO_JIT composition, original
raw-unit universes and source-selected UTF16 captures/names/marks. The final
case requires an explicit diagnostic for the compiled-EndAnchored star/ACCEPT
combination whose native JIT result differs across hosts. Eight Any/Xuc cases
check raw surrogate membership, strict supplementary widths, positive/negative
queries, ordinary class negation, NUL, empty-set failure and signed reset retry.
Eight raw code-unit cases pin
isolated surrogates, split supplementary captures, UCP/casing, CRLF entry,
references, default/disabled ALLANY anchoring and signed reset retry. The UTF
code-unit diagnostic remains required. Eight caller DotAll/Multiline cases
check direct initialization, scoped overrides, source-selected UTF16 captures,
signed reset retry and the two literal-option conflict diagnostics.
Ten caller NoAutoCapture/Ungreedy cases check anonymous suppression, renumbered
references, inverted lazy suffixes, source overrides, supplementary captures,
literal conflicts and compiled-EndAnchored PRUNE/ACCEPT candidate retries.
Eight caller Extended/ExtendedMore cases check whitespace and comments, class
spacing, scoped downgrade, reset, source-selected UTF16 and earlier caller
flags, Unicode ANY comment termination and both literal conflicts.
Eight caller DuplicateNames/MatchUnsetBackreference cases check J reset,
first-participating lookup without comparison fallback, empty unset references,
branch-reset aliases, source-selected UTF16, caller composition and both
literal conflicts. Nine caller DollarEndOnly/AltCircumflex cases check strict
end anchors, final-newline circumflex, multiline/reset interaction, CRLF scans,
source-selected UTF16 with the ten caller flags and both literal conflicts.
Eleven caller FirstLine cases check relative search windows, spanning matches,
accepted literal entry and caseless literals, JIT/interpreter/disabled-search
SKIP behavior, assertion-condition prefix filtering, supplementary reset
coordinates and retained literal conflicts.

Twelve caller optimization cases qualify terminal retries, COMMIT/start studies,
dot-star anchoring, FirstLine/SKIP, literal NoStartOptimize/casing, retained
literal conflicts, source reset/UTF mode, CRLF and later NUL-line starts.

Fourteen caller alternate-escape cases qualify wide raw units, isolated raw
surrogates, supplementary UTF16/reset captures, literal-brace ownership,
standard/extra token distinctions, FirstLine/SKIP, combined extra options,
strict escaped-value errors and retained literal conflicts.

Sixteen alternate verb-name cases qualify raw/decoded labels, wide units and
supplementary scalars, quoted delimiters, extended trivia, empty/NUL names,
named versus bare SKIP, decoded identity, escape-policy composition, strict
escaped-value errors and retained literal conflicts.

The compiler's owned source survives overwriting the original pattern buffer.
Two observed-view controls change the subject during matching. Two reuse
controls retain capture ranges, names and labels across caller buffer mutation
and subsequent matches. Six cancellation controls cover pre-cancelled compile
and match calls and interruption during matching, followed by reuse.

The word result is emitted once, after every check passes.

Sixteen caller malformed-syntax cases qualify BadEscapeIsLiteral and
AllowEmptyClass: recovery/reference rollback, empty/ALLANY atoms, original
raw/UTF16 widths, nested UTS operands, combined extra context and retained
verb-name, literal-entry and lookbehind diagnostics.

Sixteen caller lockout cases qualify NeverUtf, NeverUcp and NeverBackslashC:
accepted raw/strict modes, recovery, quoted/commented escapes and raw labels,
effective source modes, validation priority and all three literal conflicts.

Sixteen caller numeric-escape cases qualify PythonOctal and NoBackslashZero:
word octal bounds, Python byte limits, bare/multi-digit zeros, braced forms,
recovery/captures, classes, decoded/raw names and literal/error boundaries.

Sixteen caller escaped-CR cases qualify EscapedCrIsLf: remapped and unchanged
CR forms, quoting, ranges, assertions, decoded/raw labels, named SKIP, source
newlines, composed extra contexts and retained syntax/literal/UTF diagnostics.

```json
{"kind":"pcre-word-package-smoke","cases":347,"view":2,"cancellation":6,"reuse":2,"failed":0}
```

Sixteen caller-context cases check default/ANYCRLF dot and anchors, Unicode/ANYCRLF backslash-R, atomic CRLF, source overrides, accepted literal FirstLine and explicit LF-tail entry, literal source text, and retained syntax/UTF/literal-conflict diagnostics.

Sixteen literal-option cases pair each of the eight newly qualified compile conflicts with its accepted regex behavior: UCP classes, opt-in algebra, lookaround reset, and all five ASCII class controls.

Sixteen caller casing cases qualify direct restricted-casing context, literal acceptance, lexical resets, references, non-ASCII and supplementary folds, algebra and retained validation/admission failures.

Tests link the same consumer code and compare all 272 matching/no-match
protocols with the pinned PCRE2-16 reference. The 75 diagnostic protocols pin
the managed error codes and original-unit offsets. PR validation requires the
complete word result on Linux x64/.NET 8; main/release retain their broader
native-host matrix. Each job uses an isolated package restore. The package
friend assembly remains the entry point for these internal
PCRE checks. Public PCRE APIs and general cross-width release qualification
remain scheduled work.

## Literal partial package consumer

The internal byte and word partial entry points add a separate required record:

```json
{"kind":"pcre-literal-partial-package-smoke","cases":136,"view":4,"cancellation":8,"reuse":4,"failed":0}
```

These protocols exercise all four modes, Soft/Hard calls, owned original-unit
frontiers, completed/no-match/error results, casing and literal source text,
partial-JIT FirstLine behavior, NoStartOptimize, cancellation and complete/partial
reuse. Poisoned padding confirms authoritative slices. All 39 PCRE records
remain required; the existing 347 word protocols retain their meanings.
[Operation contract](../../doc/PCRE-LITERAL-PARTIAL.md)

## Finite-regex partial package consumer

The separate required result is:

```json
{"kind":"pcre-regex-partial-package-smoke","cases":192,"view":4,"cancellation":8,"reuse":4,"failed":0}
```

All four modes cover Soft/Hard priority, full capture vectors after rollback,
nullable EOF frontiers, later candidate completion, FirstLine policy gates,
source policies, owned slices, cancellation and reuse. All 40 PCRE records
remain required, including the 136 literal partial and 347 word protocols.
[Operation contract](../../doc/PCRE-REGEX-PARTIAL.md)

## Atom/repeat partial package consumer

The separate required record is:

```json
{"kind":"pcre-atom-repeat-partial-package-smoke","cases":256,"view":4,"cancellation":8,"reuse":4,"failed":0}
```

All four modes cover dot/classes/properties, greedy/lazy and group repetition,
nullable loops, capture rollback, CRLF-dot and ALLANY boundaries, explicit
admission guards, owned views, cancellation and reuse. All 41 PCRE records
remain required, including 136 literal, 192 finite-regex and 347 word protocols.
[Operation contract](../../doc/PCRE-ATOM-REPEAT-PARTIAL.md)

## Atomic/cluster partial package consumer

A separate required record qualifies atomic groups, possessive repeats and `\R`/`\X`
partial execution in all four profiles:

```json
{"kind":"pcre-atomic-cluster-partial-package-smoke","cases":256,"view":4,"cancellation":8,"reuse":4,"failed":0}
```

The probes check original-unit completed captures and frontier ranges, atomic
rollback, CR/CRLF and Unicode cluster boundaries, deferred admission, owned
slices, cancellation and reuse. All 42 distinct PCRE records remain required,
including the older 256 atom/repeat, 192 finite-regex, 136 literal and 347 word
protocols. [Operation](../../doc/PCRE-ATOMIC-CLUSTER-PARTIAL.md)

## Anchor/boundary partial package consumer

A separate required record qualifies anchors, boundaries and match-start reset:

```json
{"kind":"pcre-anchor-boundary-partial-package-smoke","cases":256,"view":4,"cancellation":8,"reuse":4,"failed":0}
```

The four-profile probes check EOF and final-newline ranges, CRLF ambiguity,
interpreter/JIT boundary behavior, reset capture vectors, explicit start-study
admission, owned views, cancellation and reuse. All 43 distinct PCRE records
remain required. [Operation](../../doc/PCRE-ANCHOR-BOUNDARY-PARTIAL.md)

## Ordinary assertion partial package consumer

The fresh package probe adds a separate required record for bounded ordinary
positive/negative lookahead and lookbehind in all four profiles:

```json
{"kind":"pcre-assertion-partial-package-smoke","cases":256,"view":4,"cancellation":8,"reuse":4,"failed":0}
```

It covers truncated and nullable bodies, Soft/Hard negative-assertion priority,
captures beyond group zero, rollback, fixed/ranged lookbehind, nested forward
assertions, repetition, outside reset, casing and supplementary scalars.
Unqualified dispatch remains rejected. The four owned-view, eight cancellation
and four reuse controls retain original-unit results. All 44 distinct PCRE
records remain required. [Operation contract](../../doc/PCRE-ASSERTION-PARTIAL.md)

## Wider assertion partial package consumer

The isolated package adds a required non-atomic/nested/reset assertion record:

```json
{"kind":"pcre-wider-assertion-partial-package-smoke","cases":256,"view":4,"cancellation":8,"reuse":4,"failed":0}
```

It qualifies assertion choices, nested lookbehind, explicit assertion-reset
opt-in, reversed complete endpoints, capture rollback and original-candidate
frontiers. The shared runner enables the reset extension explicitly for these
cases; earlier callers keep their default. All 45 distinct PCRE package records
remain required. [Operation contract](../../doc/PCRE-WIDER-ASSERTION-PARTIAL.md)

## Reference/call partial package consumer

The isolated package adds a separate required reference/call result:

```json
{"kind":"pcre-reference-call-partial-package-smoke","cases":320,"view":4,"cancellation":8,"reuse":4,"failed":0}
```

It qualifies matching/mismatching prefixes, empty/unset and duplicate-name
captures, caseless byte-width changes, direct/grouped repeats, forward and
declared calls, selected returns, recursion and called assertions/newline/grapheme
operations. Caller unset matching is enabled only by its explicit case flag.
All 46 distinct PCRE records remain required. [Operation contract](../../doc/PCRE-REFERENCE-CALL-PARTIAL.md)

## Condition partial package consumer

The isolated candidate package adds a separate required condition result:

```json
{"kind":"pcre-condition-partial-package-smoke","cases":320,"view":4,"cancellation":8,"reuse":4,"failed":0}
```

The four original-input profiles cover capture participation, recursion tests,
positive/negative assertion predicates, VERSION conditions, omitted arms,
EOF priority, capture/reset rollback and retained dispatch guards. Four source
and subject view combinations retain ownership. Eight cancellation checks and
four reuse checks keep condition state local. All 47 distinct PCRE records are
required. [Operation contract](../../doc/PCRE-CONDITION-PARTIAL.md)

## Cut/mark partial package consumer

The isolated candidate package requires a separate cut/mark result:

```json
{"kind":"pcre-cut-mark-partial-package-smoke","cases":320,"view":4,"cancellation":8,"reuse":4,"failed":0}
```

Four original-input profiles cover PRUNE/COMMIT/THEN, bare/named SKIP, MARK,
labels, EOF priority, retry ownership, captures and retained dispatch guards.
Successful label units are included in the protocol. Poisoned source/subject
views retain ownership; eight cancellation checks and four reuse checks keep
state local. All 48 distinct PCRE records are required.
[Operation contract](../../doc/PCRE-CUT-MARK-PARTIAL.md)

The terminal/script partial gate adds 320 protocols across raw8, UTF8, raw16
and UTF16, four input views, eight cancellation checks and four reuse checks.
It compares captures, original-unit ranges and successful labels for ACCEPT/FAIL
and ordinary/atomic script runs. Its NoStartOptimize/interpreter guards and
remaining admissions are documented in the
[operation contract](../../doc/PCRE-TERMINAL-SCRIPT-PARTIAL.md). The isolated
candidate now requires all 49 distinct PCRE result records. PCRE remains internal;
these friend-assembly probes do not establish public PCRE APIs.
