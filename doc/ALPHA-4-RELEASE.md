# Icod.Expressions 0.1.0-alpha.4

This prerelease adds an opt-in C.UTF-8 locale to strict POSIX BRE and ERE
matching on .NET 8, 9 and 10. Applications that use the default locale keep
invariant C behavior. The package has no external dependencies.

## Changes since alpha.3

- Use `Icod.Expressions.Bre.Provider` or `Icod.Expressions.Ere.Provider` to
  select the grammar. Both support `Default`, instance construction and async
  compilation. The original provider names retain their public API. See the
  [provider guide](https://github.com/uniblab/Icod.Expressions/blob/v0.1.0-alpha.4/doc/POSIX-PROVIDERS.md).
- Set `PosixRegularExpressionOptions.Locale` to `Locale.CUtf8` at compile time
  for wider character classes and single-scalar case matching. For example,
  `[[:alpha:]]+` matches all of `café` with this option and just `caf` under
  the default. The managed tables use a fixed glibc 2.41 snapshot. String
  captures use UTF-16 offsets and byte captures use source-byte offsets,
  including for prepared input. See the
  [locale and capture rules](https://github.com/uniblab/Icod.Expressions/blob/v0.1.0-alpha.4/doc/POSIX-C-UTF8.md).
- GNU compilation now rejects a backreference to a group defined only in a
  sibling alternative. A group closed before an alternation is available
  in every branch. See the
  [GNU backreference examples](https://github.com/uniblab/Icod.Expressions/blob/v0.1.0-alpha.4/doc/GNU-BACKREFERENCE-CONTROL.md#backreferences-across-alternatives).
- With `InvalidEncodingPolicy.Throw`, `DecoderFallbackException.Index` gives
  the offset in the supplied byte memory and `BytesUnknown` contains the first
  byte of the malformed sequence. For a slice containing `61 C3 A9 FF`, these
  are `3` and `[0xFF]`. With `PreserveBytes`, a malformed byte is distinct
  from a decoded GNU line separator with the same internal value. See the
  [decoding contract](https://github.com/uniblab/Icod.Expressions/blob/v0.1.0-alpha.4/doc/INPUT-DECODING.md).

## Qualification and limits

The managed suite covers 10,575 outcomes per target runtime. The full C-locale
release sweep performs 8,323,072 range and complement membership checks and
248,832 two-group capture searches per runtime, across BRE and ERE. The C.UTF-8 suite
checks UTF-8 capture selection and BRE backreferences. In its 26 native capture
comparisons, 20 agree with glibc and six differ on case closure, subpattern
selection or repeated capture scope. See the
[C-locale enumeration](https://github.com/uniblab/Icod.Expressions/blob/v0.1.0-alpha.4/doc/POSIX-C-LOCALE.md)
and [C.UTF-8 comparisons](https://github.com/uniblab/Icod.Expressions/blob/v0.1.0-alpha.4/doc/POSIX-C-UTF8.md#numbered-captures-and-backreferences).

Strict ERE qualification includes nested shortest and greedy repetitions.
The benchmark records elapsed time, sampled peak live managed memory and
cancellation latency on all three runtimes. At 19 repeated characters, median
sampled peak increases ranged from 6.48 to 6.63 MiB across the measured
repetition orders. These results apply to the documented patterns, inputs and
host. See the [measurements and raw data](https://github.com/uniblab/Icod.Expressions/blob/v0.1.0-alpha.4/doc/POSIX-REPETITION-COSTS.md).

Both supported locales use code-point order and single-scalar collating
elements. Language-specific collation, multi-scalar elements, normalization
and multi-character case folding remain outside their scope. GNU
`RE_NO_POSIX_BACKTRACKING` first-success selection remains deferred.
