# Internal PCRE consumer contract

The compiled [declaration snapshot](PCRE-INTERNAL-API.txt) now records 25
byte, word and shared boundary types. It extends the eleven-type byte
checkpoint from PR #293; previous byte/shared declarations and defaults are
retained. The [supported profiles](PCRE-SUPPORTED-PROFILES.md) freeze the
internal complete-match behavior after #403.

PR CI compares the built snapshot on net8.0/Linux x64. Main/release retain
broader validation. Declaration, nullability, diagnostic-value and default
changes require an explicit snapshot review. The [literal partial extension](PCRE-LITERAL-PARTIAL.md) adds separate operation
methods and result types while retaining complete signatures/defaults and
prior diagnostic values. The [finite-regex extension](PCRE-REGEX-PARTIAL.md) widens operation admission without changing this snapshot. The [atom/repeat extension](PCRE-ATOM-REPEAT-PARTIAL.md) retains those declarations. Both PCRE surfaces remain internal.

## Declaration scope

| Area | Types |
|---|---|
| Byte compilation/execution | PcreByteCompiler, PcreByteOptions, PcreByteCompileResult, PcreCompiledBytePattern |
| Word compilation/execution | PcreWordLiteralCompiler, PcreWordSequenceCompiler, PcreWordOptions, PcreWordCompileResult, PcreCompiledWordPattern |
| Byte results/diagnostics | PcreByteMatchResult, PcreByteMatch, PcreByteCapture, PcreByteDiagnostic, PcreByteDiagnosticCode |
| Word results/diagnostics | PcreWordMatchResult, PcreWordMatch, PcreWordCapture, PcreWordDiagnostic, PcreWordDiagnosticCode |
| Shared | PcreCaptureInfo, PcreMatchPolicy, PcrePartialMode, PcrePartialMatchKind |
| Literal partial results | PcreBytePartialMatchResult, PcreWordPartialMatchResult |

The snapshot includes declared public constructors, properties, fields, events
and methods, including generated record members. It also includes internal
successful-match marks, the default byte work-limit constant, and declared
internal word compiler/Match methods and both widths’ MatchPartial methods. Implementation constructors, private
helpers and compiler-generated internal local functions remain excluded.
Readonly structs, enum storage/values, option/policy defaults and exported
PCRE types are recorded. The snapshot header excludes assembly version.

## Runtime meaning

| Area | Contract |
|---|---|
| Sources | Compile consumes original visible byte or char memory and owns retained source data. No caller span survives compilation. |
| Subjects | Match reads the authoritative memory view; offsets are relative to that view. Embedded NUL and a start at the visible end are valid. Raw16 may retain isolated surrogates. |
| UTF | Strict profiles validate original encodings and report original-unit errors. Strict UTF8 validates the whole visible subject; strict UTF16 uses the qualified requested-start/lookbehind window. Width-specific tolerant/escape extensions retain separate decisions. |
| Compile result | IsSuccess requires a pattern and no diagnostic. |
| Match result | IsSuccess means completion without a diagnostic; Match may be null for completed no-match. |
| Captures | Group zero is the reported range; null is unset and zero length is empty. Explicitly permitted assertion backslash-K may reverse reported endpoints. Byte and word coordinates remain distinct. |
| Metadata | CaptureCount excludes group zero. Names use ordinal order. GetGroupNumbers is ascending; duplicate-name lookup uses native registration order and first participating capture. Marks retain width-native identity. |
| Match policy | Six per-call restrictions combine with compiled/source policies. Byte compiled defaults are option fields; word compiled defaults use Policy. |
| Partial | MatchPartial requires supported literal or regex admission and Soft/Hard mode, including qualified atomic/possessive, newline/grapheme, anchor/boundary/reset, bounded ordinary/non-atomic/nested/reset assertion forms and qualified references/calls/recursion. Complete, partial, no-match and diagnostic results are distinct; a partial owns only a width-native range, including qualified nullable EOF frontiers. EndAnchored is invalid; optimized unanchored regex FirstLine, raw bounded greedy ALLANY JIT, quantified expressions, anchored-interpreter left-context study, optimized/JIT end-assertion tails, assertions/references/calls without NoStartOptimize/interpreter dispatch, wider regex and byte-only extensions remain gated. |
| Work | MatchWorkLimit defaults to 1,000,000 and must be positive. Both executors retain the shared 1,024 runtime frame ceiling. Native resource counters are independent. |
| Source/lookbehind limits | Byte MaxPatternLength defaults to null and MaxVarLookbehind to 255. Word MaxPatternLength defaults to 4,096 with that hard source cap and a fixed 255-character variable-behind ceiling; bounded lowering remains explicit. |
| Cancellation/ownership | Compile/Match propagate OperationCanceledException. Interrupted patterns can be reused. Compiled source and result metadata survive later caller-buffer changes and subsequent matches; concurrent calls require stable input and appropriate observer synchronization. |
| Diagnostics | Both distinct enums/shapes are snapshotted. Feature tests pin owning positions and priority; managed opener positions are not equated to native end-of-token offsets. |

The [four-mode source/caller inventory](PCRE-FOUR-MODE-ADMISSION.md),
[profile manifest](PCRE-SUPPORTED-PROFILES.json), feature suites and package
records provide behavioral evidence independent of declaration inspection.
Public APIs, wider regex partial matching, iteration, substitution, performance closure
and consumer migration follow the [delivery gates](PCRE-SUPPORTED-PROFILES.md#public-delivery-exit-criteria).

The [atomic/cluster partial operation](PCRE-ATOMIC-CLUSTER-PARTIAL.md) qualifies
atomic commit, newline iterator dispatch and grapheme EOF/context behavior
without changing these declarations.

The [anchor/boundary/reset operation](PCRE-ANCHOR-BOUNDARY-PARTIAL.md) preserves
original-candidate frontier ranges independently of reported match-start resets,
with explicit native EOF, reverse-context and start-study qualification.

The [ordinary assertion operation](PCRE-ASSERTION-PARTIAL.md) qualifies positive/negative
lookahead and lookbehind through existing frames, including bounded reverse
windows and captures beyond group zero. Assertion partial calls require
NoStartOptimize and interpreter dispatch; complete admission and graphs retain
their contract.

The [wider assertion operation](PCRE-WIDER-ASSERTION-PARTIAL.md) retains non-atomic
choices and nested UTF context windows. Assertion-local reset requires its
existing opt-in and can reverse complete endpoints; partial frontiers retain
the original candidate. Existing interpreter/NoStartOptimize guards remain.

The [reference/call operation](PCRE-REFERENCE-CALL-PARTIAL.md) adds prefix-aware
reference EOF checks and partial call targets while retaining complete graphs,
return checkpoints and bounded recursive frames. References/calls and DEFINE
declarations require NoStartOptimize and interpreter dispatch. Native resource
counters remain independent; unproductive cycles retain controlled product
depth/work diagnostics.
