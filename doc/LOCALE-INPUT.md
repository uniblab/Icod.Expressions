# Malformed input in UTF-8 profiles

The [input tests](../tests/Locales/LocaleInputTests.cs) exercise public
strict BRE, strict ERE and all thirteen canonical GNU configurations with
`en_US.UTF-8`, `de_DE.UTF-8`, `tr_TR.UTF-8` and `cs_CZ.UTF-8`.
[GNU C.UTF-8](GNU-C-UTF8.md) runs the same input checks except those
requiring language-specific collation or multi-scalar elements.
The caller selects decoding independently of the locale. The tests use
the [managed decoding contract](INPUT-DECODING.md) and explicit source
offsets. The [native execution comparisons](GNU-LOCALE-EXECUTION.md)
cover valid UTF-8 and keep their own counts.

## One byte, three interpretations

Consider a source containing `61 FF 62`. The middle byte is malformed
in UTF-8. Each successful capture of the middle unit returns exactly
`FF` at the half-open byte span [1, 2).

| Mode | Unit at byte 1 | Consequence |
| --- | --- | --- |
| UTF-8 preserve | Opaque byte | Dot and a negated list can consume it. It cannot supply a letter, a collating element or a U+F00FF line separator. |
| UTF-8 replace | U+FFFD | The replacement is an ordinary scalar. A GNU U+FFFD separator creates internal line boundaries. |
| Raw bytes | U+00FF (`ÿ`) | The unit belongs to the alphabetic class and counts as a word character. Raw mode also works with the throw policy selected. |

With UTF-8 throw, decoding fails before search. Each of the 128 lone
bytes `80` through `FF` follows a valid `é` in a slice of a larger
buffer. The tests check the exception type, index 2, a copy of the first
bad byte and the message. Neither a possible earlier match nor a bad
start offset takes precedence. A separate start beyond malformed input
still reports the first bad byte. Preparing input applies the same
validation to the complete slice.

## Boundaries and source values

The mixed subject has 44 bytes. It includes valid two-, three- and
four-byte scalars, a stray continuation, overlong forms, an encoded
surrogate, values above U+10FFFF, an interrupted sequence and a truncated
final sequence. The expected offsets come from explicit widths. Each
malformed byte consumes one unit under preserve and replace.

For dot and a captured U+FFFD, the tests request forward and exact matches
at offsets −1 through 45 in all three modes. A start inside a valid UTF-8
scalar gives `InvalidStartByteOffset`. A start at the end gives a valid
miss for these patterns. The tests compare whole and capture spans and
bytes on ordinary and prepared input, synchronously and asynchronously.
Separate mutation checks distinguish ordinary source slices from prepared
snapshots and verify that changing returned bytes leaves later matches intact.

Isolated UTF-16 surrogates match as replacement units and retain their
original code units in the returned string and capture. The tests also
check a real U+FFFD, NUL and the invalid start inside a valid surrogate
pair. In patterns, strict BRE and ERE reject NUL and isolated surrogates
at the original UTF-16 index. The GNU literal probes accept NUL and treat
an isolated surrogate as U+FFFD.

## Interactions with matching

- A preserved `FF` and a real U+F00FF stay distinct in literals, brackets,
  references and GNU line handling. A range and an equivalence class
  distinguish lone `E9` from the two valid UTF-8 bytes for `é`.
- In `iL` followed by `B7`, then `·IL·iL·`, raw mode can match the first
  `L·` element. UTF-8 preserve and replace must retry. With case folding,
  the initial `i` can match `I` in the next candidate in three profiles.
  Turkish still selects the final lowercase candidate. The same checks
  run with prefix acceleration available and with a finite work limit.
- A malformed byte after U+0CC6 U+0CC2 leaves the two-scalar Kannada
  element intact. The three-scalar element ending in U+0CD5 can only
  match at the next complete occurrence.
- For a captured dot followed by a numeric reference, `FF EF BF BD`
  matches under replace. Group 1 occupies one byte, and its reference
  consumes three. Reversing the units gives group 1 three bytes.
  Preserve rejects both pairs and requires identical opaque bytes.
  Folding and capture suppression are tested independently.

## Counted coverage

| Cases | Outcomes per runtime |
| --- | ---: |
| Five groups of checks × 15 grammars × four locales | 300 |
| Numeric escapes in strict BRE and 13 GNU configurations, including literal-digit controls for Awk and PosixMinimalExtended | 56 |
| GNU custom separators and word boundaries, including disabled operators in Awk and PosixAwk | 52 |
| Six groups of GNU C.UTF-8 checks × 13 configurations | 78 |
| **Total for the locale-input subset** | **486** |

The [test contract](../packaging/test-results.json) counts each theory row
once. The loops over bytes, offsets, flags and input paths are assertions
within those rows. Run the subset on each target framework with

```sh
for tfm in net8.0 net9.0 net10.0
do
  dotnet test tests/Icod.Expressions.Tests.csproj -c Staging -f "$tfm" \
    --filter FullyQualifiedName~LocaleInputTests || exit 1
done
```

The [operation tests](LOCALE-OPERATIONS.md) extend these checks to
concurrent reuse, cancellation and finite work limits.
