# Matching strings and bytes

All public providers return the same compile and search result types.
Import `Icod.CommandFramework.RegularExpressions` for shared results,
search options and prepared-input extension methods. Import
`Icod.CommandFramework.Text` for the decoding enums. Both namespaces
ship in the Icod.Expressions package.

## 1. Compile once and handle three search outcomes

Choose a [dialect and locale](DIALECTS.md) when compiling. If the
`RegularExpressionCompileResult` has `IsSuccess == false`, inspect
`Diagnostic`. Otherwise retain its `Expression`. The compiled expression
exposes the original `Pattern` and the number of syntactic groups in
`CaptureCount`. It can be reused for independent, concurrent searches.

| Search outcome | `IsSuccess` | `IsMatch` | `Match` | `Diagnostic` |
| --- | --- | --- | --- | --- |
| Match, including one of zero length | True | True | Whole match and captures | Null |
| Completed search with no match | True | False | Null | Null |
| Controlled failure | False | False | Null | Code and message |

Do not treat a work limit as proof that a string contains no match.
For a complete example see [report failures](../samples/README.md#report-failures).

## 2. Choose units and ownership

| Input to `Match` | Matching units | Start option | Reported position | Matched value |
| --- | --- | --- | --- | --- |
| `string` | Decoded scalars | `StartIndex` | `Index`, `Length` in UTF-16 code units | Original text |
| `RegularExpressionPreparedStringInput` | Scalars decoded once | `StartIndex` | UTF-16 code units | Original text |
| `ReadOnlyMemory<byte>` with default UTF-8 | Decoded scalars and preserved malformed units | `StartByteOffset` | `ByteIndex`, `ByteLength` | Slice of supplied memory |
| Byte memory with `TextDecodingMode.Bytes` | One unit per byte, U+0000 through U+00FF | `StartByteOffset` | Source bytes | Slice of supplied memory |
| `RegularExpressionPreparedByteInput` | Chosen at preparation | `StartByteOffset` | Source bytes | Copy from the snapshot |

For the text `A😀éZ` the following are the valid start boundaries under
string and well-formed UTF-8 matching. Each offset is zero-based.

| Position | Before A | Before 😀 | Before é | Before Z | End |
| --- | ---: | ---: | ---: | ---: | ---: |
| UTF-16 index | 0 | 1 | 3 | 4 | 5 |
| UTF-8 byte offset | 0 | 1 | 5 | 7 | 8 |

A dot at the emoji can consume one scalar and report length 2 in a
string or 4 in UTF-8. In raw mode the same encoded emoji occupies four
separate units. A UTF-8 locale controls character behavior. It does not
decode raw bytes a second time.

Offsets are relative to the **memory passed to the call**. If the input
is a slice starting at file byte 8,192 and a capture reports byte index 7,
its file position is 8,199. Keep the backing buffer intact while reading
ordinary byte results, including captures. Copy the needed slices before
returning a rented buffer to its pool. The [redaction example](HOWTO-RECORDS.md#replace-only-the-captured-bytes)
copies unchanged spans directly from the source, including malformed bytes.

### Repeated searches

For a single lookup, pass the string directly. When scanning a string
repeatedly or applying several patterns to it, call
`RegularExpressionPreparedStringInput.Prepare(text, cancellationToken)`
once. Pass the result to `expression.Match` or `expression.MatchAsync`
with the same `RegularExpressionMatchOptions` as an ordinary string.
The [successive matches example](../samples/README.md#find-successive-matches)
shows how to move `StartIndex` past empty matches.

The prepared object retains the original string, decoded units and the
map back to UTF-16 while it is reachable. Its `Length` equals `text.Length`.
Both the text and the map can serve concurrent searches with different
patterns and locales. Each call has its own start position, cancellation
token and work budget. A token used during preparation applies only to
that step. Pass a token to each search you want to cancel.

Both prepared types use extension methods in
`Icod.CommandFramework.RegularExpressions`. Built-in expressions use the
stored units. An external `ICompiledRegularExpression` receives the original
string or a copy of the stored bytes through its ordinary methods.

`RegularExpressionPreparedByteInput.Prepare` copies and decodes the source
once. It retains `InputOptions` and the original byte `Length`. Search it
with multiple expressions or new `RegularExpressionByteMatchOptions`.
The snapshot protects later searches from edits to the source or to a
previous result. Preparation and copying returned values have a cost.
See [prepare a byte buffer](../samples/README.md#prepare-a-byte-buffer).

## 3. Handle malformed input deliberately

The default `RegularExpressionInputOptions` selects `TextDecodingMode.Utf8`
and `InvalidEncodingPolicy.PreserveBytes`.

| Policy | What the matcher sees | Consequence |
| --- | --- | --- |
| `PreserveBytes` | A distinct opaque unit for each malformed byte | A backreference can distinguish different malformed bytes. A valid private-use scalar cannot impersonate one. |
| `Replace` | Replacement characters | Different malformed bytes can compare equal. Byte values still come from the original source. |
| `Throw` | Decoding stops at the first malformed sequence | `DecoderFallbackException.Index` is relative to the supplied memory and `BytesUnknown` contains the first offending byte. |

The decoder processes the entire supplied input before searching. An early
possible match cannot hide a malformed suffix under `Throw`. Preparing a
buffer applies this policy during `Prepare`. Byte mode bypasses UTF-8
decoding. Malformed UTF-16 **subjects** use replacement units with original
source coordinates. Strict **patterns** have separate encoding and NUL
validation. See [decoding details](INPUT-DECODING.md) and
[example outputs](../samples/README.md#choose-a-decoding-policy).

## 4. Control where the search starts

Set `RegularExpressionMatchOptions.StartIndex` for strings or
`RegularExpressionByteMatchOptions.StartByteOffset` for bytes. Both
default to zero. For byte memory, `inputOptions` selects decoding and
`matchOptions` selects positioning. Use named arguments when omitting
the first of these.

| Search on `"xab"` | Start | `RequireMatchAtStart` | Result |
| --- | ---: | --- | --- |
| `b` | 1 | False | Match at 2 |
| `b` | 1 | True | No match |
| `ab` | 1 | True | Match at 1 |
| `^ab` | 1 | True | No match, because the subject still starts at 0 |

An exact start lets a parser [stop at the first invalid field](HOWTO-RECORDS.md#stop-at-the-first-invalid-field).
To validate a whole input, also verify the end or use appropriate anchors.
Slicing the input changes its outer boundaries and resets the offset to
zero. Passing a start position retains the preceding context, including
word and line boundaries.

`NotBeginningOfLine` and `NotEndOfLine` suppress the outer boundary
for `^` and `$` respectively. Enabled internal line boundaries remain
available. These flags do not consume a character.

To iterate, choose an overlap policy. For non-overlapping results continue
at the end of a positive-length match. After an empty match, advance from
its actual start to the next decoded boundary or stop at end of input.
The [string loop](../samples/README.md#find-successive-matches) handles
a supplementary scalar and a final empty result. The [byte loop](HOWTO-RECORDS.md#advance-after-an-empty-byte-match)
also handles an invalid byte and a truncated UTF-8 sequence.

## 5. Distinguish a missing group from an empty one

Groups are numbered in opening-parenthesis order. Group 1 is
`match.Captures[0]`. `match.Value` holds the whole span. With
`SuppressCaptures = true` the collection is empty even if `CaptureCount`
is positive. Internal grouping, selection and references still operate.
Try [using a backreference without returning groups](../samples/README.md#use-a-backreference-without-returning-groups).

| Group state | `Success` | Index | Length | String value | Byte value |
| --- | --- | ---: | ---: | --- | --- |
| Participating | True | Source start | Positive | Source text | Source bytes |
| Participating but empty | True | Valid boundary | 0 | Empty string | Empty memory |
| Absent | False | −1 | 0 | Null | Empty memory |

A repeated capture reports the selected occurrence. In strict ERE,
`((a)|b)*` on `ab` ends with group 1 capturing `b` and group 2 absent.
Use [the group example](../samples/README.md#inspect-optional-groups)
to see the two zero-length cases side by side. GNU matching normalizes
incomplete native register pairs to complete source spans according to
[its capture contract](GNU-CAPTURE-RESULTS.md).

## 6. Bound work and handle cancellation

The strict and canonical GNU compile options default to a nesting depth
of 256 and `MaximumMatchStates = Int32.MaxValue`. Both values must be
positive. Each search gets a fresh budget, including searches on prepared
input. All retries within one search draw from that same budget.

Strict POSIX charges for each attempted start. For example, searching
for `z` in `ééz` takes four units, three starts and one successful transition.
GNU charges one unit for the successful transition in this example. With
`MaximumMatchStates = 1`, strict matching returns `MatchResourceLimitExceeded`
and GNU finds `z`. See [how the budget is spent](LOCALE-OPERATIONS.md#how-the-budget-is-spent)
for exact starts and bracket expressions.

The work counter does not measure elapsed milliseconds or cap the memory
needed to decode the input. Finite budgets bypass prefix, anchor,
required literal and [leading bracket](LEADING-BRACKET-SEARCH.md) shortcuts
to keep accounting consistent. For externally supplied
patterns, bound both subject and pattern sizes, choose a work limit using
representative cases, and pass a cancellation token.

`CompileAsync` and `MatchAsync` return `ValueTask` results. The current
implementation performs CPU work inline and can throw before returning.
Put the call and `await` inside the same `try` when [handling cancellation](../samples/README.md#cancel-one-search-and-reuse-the-expression).
An observed cancellation throws `OperationCanceledException`. A malformed
byte under `Throw` raises `DecoderFallbackException`. Invalid arguments
and unsupported profile capabilities also raise exceptions.

See [work accounting](POSIX-WORK-LIMITS.md), [locale operations](LOCALE-OPERATIONS.md)
and [repetition measurements](REPETITION-STORAGE.md) for what the limits cover.

## 7. Diagnose a failure

Branch on `RegularExpressionDiagnostic.Code`. Display `Message` to the
reader. When present, `PatternIndex` is a UTF-16 index in the original
pattern, even for a byte search. Match-time diagnostics leave it null.

| Diagnostic codes | Check first |
| --- | --- |
| `TrailingEscape`, `UnterminatedBracketExpression`, `UnterminatedSubexpression`, `UnmatchedClosingSubexpression` | Inspect the pattern after host-language escaping. Check the selected group spelling and delimiters. |
| `InvalidRepetitionOperator`, `InvalidInterval` | Inspect the preceding atom, bounds and active interval delimiters. |
| `InvalidBackReference` | Check the dialect, opening order, closing parenthesis and alternate branch scope. |
| `InvalidRange`, `InvalidCharacterClass`, `UnsupportedCollatingElement` | Check bracket nesting, locale, ordering, class spelling and whether the element exists. |
| `UnsupportedSyntax` | Check the selected grammar and pattern encoding against its contract. |
| `NestingDepthExceeded` | Reduce nesting or review the compile limit. |
| `InvalidStartIndex`, `InvalidStartByteOffset` | Check units, slice origin, bounds and scalar boundaries. |
| `MatchResourceLimitExceeded` | Treat the search as incomplete. Review the workload and configured budget before retrying. |

For examples where several errors compete, see [diagnostic precedence](POSIX-DIAGNOSTICS.md).
