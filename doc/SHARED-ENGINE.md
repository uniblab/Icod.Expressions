# Shared POSIX and GNU engine

The public providers choose the grammar and matching rules. The implementation lives under
`Icod.Expressions.Internal`. The library exposes the same compiled-expression
interfaces, results and diagnostics as before the refactor. Strict compile
options now also select [C or C.UTF-8](POSIX-C-UTF8.md). For example,
strict ERE `a+?` on `aaa` selects the first `a`. The shared matcher preserves
that shortest choice when it converts the result to UTF-16 or byte offsets.

| Namespace | Responsibility |
|---|---|
| [Posix](../src/Internal/Posix) | Check pattern encoding, select the strict grammar and locale, and apply range, capture and search-start rules. |
| [Gnu](../src/Internal/Gnu) | Compile the effective options selected by GNU Basic, Extended or Emacs, including the named GNU profiles. |
| [Parsing](../src/Internal/Parsing) | Parse the pattern once. Return executable nodes or a diagnostic. Identify a required literal prefix conservatively. |
| [Matching](../src/Internal/Matching) | Search the nodes, enforce the work limit and convert the selected spans to public results. |
| [Text](../src/Internal/Text) | Decode subjects, map source boundaries, own prepared snapshots and provide ASCII character operations. |

## One search path

[CompiledExpression](../src/Internal/Matching/CompiledExpression.cs) receives a
decoded subject from an ordinary call or a prepared snapshot. The search works
in decoded units. For example, the boundary after `😀` has unit index 1,
UTF-16 index 2 and UTF-8 byte offset 4. Every source offset inside that
character fails the boundary check.

An eligible literal prefix is computed once per compiled expression. A complete
literal can return its span directly. A partial prefix identifies candidate
starts, each with its own match context. Finite work limits disable prefix
acceleration so every attempted start draws from the same budget. A pattern
containing LF also bypasses the optimization when LF separates GNU alternatives.

A [required literal](REQUIRED-LITERAL-SEARCH.md) can also occur after a
variable part of the pattern. The compilers identify such a run in the
parsed tree. After offset validation, its absence can rule out all remaining
starts at once. Its presence leaves the existing search order intact.

[SearchResult](../src/Internal/Matching/SearchResult.cs) maps matches and
participating captures back to the original source. Unmatched groups retain
their nonparticipating state. Ordinary byte results refer to the supplied
memory. Prepared byte results copy each returned value to protect the snapshot.
See [decoding and error policies](INPUT-DECODING.md).

## Verification

The [text tests](../tests/Text/DecodedInputTests.cs) exercise the decoder
without compiling a pattern. They cover all byte values, ASCII case pairs,
valid and malformed text, sliced input, cancellation, prepared ownership
and both directions of the boundary map. Existing tests compare the ordinary
and prepared APIs across the five grammars.

The [original manifest](Icod.Expressions-A05-Source-Blobs.txt) still identifies
all 35 extracted files. The [correction ledger](Icod.Expressions-Source-Corrections.json)
records 27 changed entries, including documentation-only changes to the
shared public types. Eight original files remain byte-identical.
An in-place correction records a single hash. A move or split lists each
destination and its hash, including any portion retained at the original path.
The [verifier](../tools/VerifySourceManifest.ps1) checks 46 current files and
rejects stale originals, unsafe paths, duplicate destinations and source drift.
The historical comparison still checks the original 35 paths and hashes.

The 13 frozen test files retain their original names and contents. Two
[test-only aliases](../tests/PreparedInputAliases.cs) resolve their internal
prepared-input names. No compatibility types were added to the library.
