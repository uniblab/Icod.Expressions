# Input decoding and source offsets

POSIX and GNU BRE/ERE searches decode their subject once per
ordinary call and reuse that representation across literal-prefix retries.
Prepared inputs retain it across calls.

A search for ERE `a(b)` in a long string of `a` characters tries many candidate
starts before returning no match. Previously, the prefix wrapper decoded the
subject and called the inner matcher's public search for each candidate. Every
call decoded the complete original subject again. Even this simple pattern
therefore incurred quadratic decoding work and allocations.

## Implementation and contracts

The [byte-domain qualification](BYTE-DOMAIN-QUALIFICATION.md) adds strict
BRE/ERE checks of all byte-sized scalar values in C and C.UTF-8, including
capture widths, decoded-unit references and all malformed leading bytes under
preserve, replace and throw policies.

The [named locale tests](LOCALE-INPUT.md) apply these contracts to the
four internal language profiles in strict BRE, strict ERE and all thirteen
canonical GNU configurations. They include broken collating elements,
source widths across backreferences and searches at every byte offset of
a mixed valid and malformed subject.

The [shared matcher](SHARED-ENGINE.md) accepts a decoded subject in both
`MatchDecoded` overloads. Ordinary searches decode once. Prepared searches
reuse the stored units. Each overload validates its source offset before
entering the same search loop. The [required literal scan](REQUIRED-LITERAL-SEARCH.md)
starts at that validated boundary. An opaque byte interrupts a literal run.
Prefix retries advance by decoded units.
The matcher converts the selected span and captures to source coordinates once.

For ordinary input, the source map and buffers belong to one synchronous search. Async calls
continue to perform that same CPU-bound operation without thread-pool offloading.
Compiled expressions keep no subject cache. Each candidate retains a fresh
match context and the existing selection, flags and cancellation behavior.
Concurrent searches remain independent.

- Ordinary and [prepared strings](MATCHING.md#repeated-searches) keep
  original UTF-16 positions and source substrings. String preparation
  retains the immutable source and its decoded representation.
- Ordinary byte results and captures retain slices of the caller's original
  memory, including when the supplied input is a slice of a larger buffer.
- Public prepared byte input continues to own its snapshot and return copies
  of matched values and participating captures.
- Invalid start positions keep their diagnostics. Malformed UTF-8 is decoded
  across the full supplied input before searching, preserving the selected
  preserve, replace or throw policy and its error ordering. Malformed UTF-16
  subjects retain the existing replacement-unit and original-source behavior.
- Finite `MaximumMatchStates` bypasses prefix, [anchor](REQUIRED-LITERAL-SEARCH.md#anchored-searches),
  required literal and [leading bracket](LEADING-BRACKET-SEARCH.md)
  optimizations. Each search retains the same work accounting and
  resource-limit diagnostics.

## Compact source mapping

The [decoder](../src/Internal/Text/DecodedInput.cs) writes scalars directly
into an array. While each scalar consumes one source position, its index
is also its source offset. A string without surrogate pairs, raw bytes
and ASCII in UTF-8 need no offset table. A lone UTF-16 surrogate still
consumes one position and yields a replacement character.

The first scalar that consumes multiple positions starts the offset
table. For example, `ab😀z` has four matching units and five boundaries.

| Representation | All source offsets | Stored offsets |
| --- | --- | --- |
| UTF-16 string | 0, 1, 2, 4, 5 | 2, 4, 5 |
| UTF-8 bytes | 0, 1, 2, 6, 7 | 2, 6, 7 |

The first stored offset is also the index of that unit. Later captures
use the stored offsets, including the end of input. A search starting
at offset 3 would split the emoji in either representation and receives
the existing invalid-boundary diagnostic.

Only a malformed byte under `PreserveBytes` requires the decoder to
allocate flags for opaque units. Both the first and subsequent characters
of a literal reject those units, even if the pattern contains the same
private-use value. The decoder trims excess scalar and flag storage after
decoding a mixed-width subject. Prepared byte input still owns a separate
copy of the source.

## UTF-8 exception details

With `InvalidEncodingPolicy.Throw`, a malformed UTF-8 sequence raises
`DecoderFallbackException` during `Match`, `MatchAsync` or
`RegularExpressionPreparedByteInput.Prepare`. The exception's `Index` is the
zero-based byte offset of the first malformed sequence within the supplied
memory. `BytesUnknown` contains a copy of its first byte, consistent with
the decoder's per-byte handling of malformed input.

For example, if a slice contains `61 C3 A9 FF`, the initial `aé` occupies
three bytes. The exception reports `Index` 3 and `BytesUnknown` equal to
`[0xFF]`, even when the pattern matches the initial text. If the slice ends
after `61 C3`, the truncated sequence instead gives index 1 and `[0xC3]`.
Bytes outside the slice do not affect decoding or the reported offset.

## Preserved bytes and line separators

With UTF-8 `PreserveBytes`, each malformed byte occupies one opaque matching
unit. The decoder stores the byte using a private-use value and records its
origin separately. The GNU matcher checks both when identifying a line
separator. Only a decoded character can create an internal boundary for
`^` or `$` or trigger separator exclusion for `.` or a negated bracket.

For example, set `LineSeparator` to U+F00FF, enable newline anchors and
exclude the separator from dot and negated brackets.

| Input bytes (hex) | `a.b` and `a[^x]b` | `a$` | `^b` |
| --- | --- | --- | --- |
| `61 FF 62` | Match all three bytes | No match | No match |
| `61 F3 B0 83 BF 62` | No match | Match at byte 0 | Match at byte 5 |

The second row contains the actual UTF-8 encoding of U+F00FF. Its four bytes
form one character. The first row preserves the original byte `FF`, including
in capture values. With `Replace`, a replacement character can act as a
U+FFFD separator. In raw byte mode, `FF` can act as a U+00FF separator.

## Compact decoding measurements

The [results for all three runtimes](COMPACT-DECODING.csv) compare
[main after #514](https://github.com/uniblab/Icod.Expressions/commit/ad9eafaed889a969c6976f53153aeb76242713d4)
with compact decoding. Each row below shows the median managed bytes
allocated per call on .NET 10.0.0 for 8,192 UTF-16 positions or bytes.
The strict ERE literal `x` matches at the start, so these searches
include decoding the whole input and returning one match.

| Operation | Input | Before | After |
| --- | --- | ---: | ---: |
| Match `x` | ASCII string | 139,656 | 32,984 |
| Match `x` | String starting with `x`, followed by `界` characters | 139,656 | 32,984 |
| Match `x` | String of `x` ending in one `😀` | 139,648 | 65,872 |
| Match `x` | ASCII as UTF-8 | 147,912 | 32,992 |
| Match `x` | Raw bytes | 73,984 | 32,968 |
| Prepare | ASCII string | 139,576 | 32,904 |
| Prepare | ASCII as UTF-8 | 156,110 | 41,160 |
| Prepare | String of `😀` | 102,712 | 98,552 |
| Prepare | Repeated `FF` bytes, preserve | 156,110 | 49,376 |
| Prepare | Repeated `FF` bytes, replace | 156,086 | 41,136 |
| Miss with `ERROR` | Already prepared ASCII string or UTF-8 | 64 | 64 |

The largest savings occur when every source position is a boundary.
The prepared miss reuses decoded units in both versions. Elapsed times
for ordinary matches at the start of long ASCII strings and UTF-8 inputs
improved on all three runtimes.
Some short, raw-byte, supplementary-character and prepared searches took
longer. The [36 regression cases](../tests/InputDecoding/CompactDecodingTests.cs)
check allocation bounds and behavior independently of timing.

### Reproduce compact decoding measurements

Use SDK 10.0.100 and runtimes 8.0.34, 9.0.23 and 10.0.0. Copy
`Program.cs` and [InputDecoding.cs](../tools/PosixRepetitionBench/InputDecoding.cs)
from this revision into `tools/PosixRepetitionBench` in a separate #514
checkout. Run the same commands at both revisions.

```sh
export DOTNET_PROCESSOR_COUNT=2
dotnet build tools/PosixRepetitionBench -c Release -m:1
for tfm in net8.0 net9.0 net10.0
do
    dotnet "tools/PosixRepetitionBench/bin/Release/$tfm/PosixRepetitionBench.dll" --input-decoding
done
```

The benchmark checks every result. It excludes compilation, source
construction and one warm-up trial. Only the preparation workloads time
preparation. Each measured trial averages 256 calls for inputs up to
256 source positions and 16 calls for longer inputs. The CSV gives
medians of 40 trial averages, five from each of eight runs. The baseline
ran first in runs 1, 4, 5 and 8. The host ran Debian 13 x64 with tiered
compilation disabled and nonconcurrent workstation GC. Wall-clock times
include concurrent verification work. Allocation counts measure cumulative
bytes on the calling thread. Peak live memory is a separate measure.

## Successive string searches

One call can retry several starts with a single decode. A loop that calls
`Match(string, ...)` for each successive hit decodes the string again on
each call. [Preparing the string](../samples/README.md#find-successive-matches)
lets the built-in matcher reuse the decoded units and their boundaries
throughout the loop.

The table gives cumulative managed allocations in bytes for a complete
scan of a string of `a` characters with the strict ERE literal `a`.
The string counts were identical on .NET 8.0.34, 9.0.23 and 10.0.0
on Linux x64, Debian 13, Release.

| Matches | Ordinary string | Prepare once | All prepared searches | Prepared total |
| ---: | ---: | ---: | ---: | ---: |
| 500 | 1,108,000 | 2,136 | 64,000 | 66,136 |
| 1,000 | 4,216,000 | 4,136 | 128,000 | 132,136 |
| 2,000 | 16,432,000 | 8,136 | 256,000 | 264,136 |
| 4,000 | 64,864,000 | 16,136 | 512,000 | 528,136 |

Doubling the subject here doubles the number of calls and the amount
decoded by each ordinary call. Preparing once keeps the total decoding
work proportional to the length of the subject.

The [benchmark](../tools/PosixRepetitionBench/SuccessiveMatches.cs)
warms each path on 32 characters. It measures preparation separately,
then creates search options and checks one match at each successive
UTF-16 index. It excludes compilation and input construction. The same
run records prepared UTF-8 for comparison. These counts describe
allocations for this workload. Elapsed time, peak memory and the cost of
evaluating other patterns can vary independently.

Run from the repository root, selecting the desired target framework.

```sh
dotnet run --project tools/PosixRepetitionBench -c Release -f net10.0 -- --successive-matches
```

## Allocation evidence

The [recorded measurements](INPUT-DECODING-ALLOCATIONS.csv) compare merged
`de34d7e` with the [original prefix retry correction](https://github.com/uniblab/Icod.Expressions/commit/bb1a4fd18442a14a899348878a80864f2be5180a)
before compact decoding. Those measurements used Linux x64, Debian 13,
Release, C# 13 and
.NET 8.0.34, 9.0.23 and 10.0.16. Both strict providers were tested with
`a[bc]` and their respective grouped `a(b)` spellings. Each subject consists
entirely of ASCII `a` characters and every search returns no match.

Compilation, input construction and preparation occur before measurement.
Each expression and input mode first searches a 32-character subject to warm
the path. The counter delta around one subsequent synchronous call records
cumulative managed allocations. Peak live memory and elapsed time were not
measured. The CSV also records the prepared-input call at each size.

Representative .NET 10 results for 2,048 characters follow, in MiB.

| Strict ERE pattern | Input | Before | After |
|---|---|---:|---:|
| `a[bc]` | String | 69.67 | 1.16 |
| `a[bc]` | Raw bytes | 37.43 | 1.14 |
| `a[bc]` | UTF-8 | 73.79 | 1.16 |
| `a(b)` | String | 72.10 | 3.58 |
| `a(b)` | Raw bytes | 39.85 | 3.56 |
| `a(b)` | UTF-8 | 76.22 | 3.58 |

The larger-input allocation is about twice the 1,024-character result after
the correction. Both strict providers and all three measured runtimes show
the same improvement. Capture-history construction and the exhaustive matcher
still allocate. This correction does not establish a general linear-time
or bounded-memory engine. The subsequent [capture-history optimization](CAPTURE-HISTORY.md)
addresses repeated child-array copying separately.

## Regression checks and extraction

The original 68 outcomes in `tests/InputDecoding/InputDecodingTests.cs` include 30
allocation-growth regressions across five providers, two pattern shapes and
three input modes. All 30 fail against merged `de34d7e` and pass with this
correction. These checks warm each path, take the minimum of three synchronous
allocation samples, and compare 512- and 1,024-character no-match subjects.
The upper bound is 2.75 times the smaller allocation plus 128 KiB of allowance
for runtime overhead. This catches the former quadratic growth without using
wall-clock timing.

The other 38 outcomes cover earliest and longest matches, numbered captures,
nonzero starts, UTF-16 and byte coordinates, source values, boundary flags,
malformed encodings, cancellation during retries, concurrent calls, finite
budgets and byte-result ownership. Ordinary, async and prepared APIs are
compared where applicable. The existing package consumer and all conformance
corpora remain required.

Nine more outcomes bring this subset to 77. They compare all 128 possible
standalone malformed bytes (`80` through `FF`) with the corresponding valid
private-use characters on ordinary and prepared byte inputs, synchronously
and asynchronously. They also cover inherited GNU options, mixed input,
capture offsets, finite budgets, raw bytes and replacement decoding.

See the [current test requirements](../tests/README.md#current-test-requirements).
The public API snapshots, original 35-source manifest, 214 frozen GNU tests
and 44-case parity fixture remain pinned. The existing malformed-input tests check the exception
fields and message across five providers. The 13 canonical GNU profiles also
check the exception fields. Another ten [direct tests](../tests/Text/DecodedInputTests.cs)
exercise the shared text layer independently of either grammar.
