# Shared POSIX and GNU engine

The [public providers](DIALECTS.md) choose the grammar and matching rules.
All of them compile to `ICompiledRegularExpression`. The implementation
under `Icod.Expressions.Internal` keeps syntax, character policy and subject
decoding separate. Strict ERE `a+?` on `aaa` selects the first `a`. The
shared matcher preserves that shortest choice when converting the result
to UTF-16 or byte offsets.

| Namespace | Responsibility |
|---|---|
| [Posix](../src/Internal/Posix) | Check pattern encoding, select the strict grammar and locale, and apply range, capture and search-start rules. |
| [Gnu](../src/Internal/Gnu) | Compile the effective options selected by GNU Basic, Extended or Emacs, including the named GNU profiles. |
| [Parsing](../src/Internal/Parsing) | Parse the pattern once. Return executable nodes or a diagnostic. Identify a required literal prefix conservatively. |
| [Matching](../src/Internal/Matching) | Search the nodes, enforce the work limit and convert the selected spans to public results. |
| [Text](../src/Internal/Text) | Decode subjects, map source boundaries, own prepared snapshots and provide ASCII character operations. |
| [Locales](../src/Internal/Locales) | Read generated scalar tables and bind language profiles to embedded collation resources. |

## What belongs to a compiled expression?

Compilation resolves the provider's options and character policy, checks
the pattern and builds executable nodes. Strict providers validate the
`Locale` enum before applying an optional `LocaleProfile`. The GNU factory
selects its locale before the caller supplies syntax flags. Both paths
use the same versioned [catalog](LOCALE-PROFILES.md) and apply different
case and range rules where required.

The expression can retain literal search information and capture metadata.
It does not retain the caller's subject. Start offsets, execution flags,
work counters, cancellation and capture histories belong to individual
searches. Prepared input can outlive a search and serve several expressions.
The [prepared string extensions](../src/RegularExpressions/CompiledRegularExpressionPreparedStringInputExtensions.cs)
pass the stored input to the same built-in matcher used for prepared bytes.
The input retains the string and its boundary map. Applying a second locale
changes the comparison rules while the decoded units stay the same.

### A Czech bracket from pattern to result

Consider strict ERE `([[.ch.]])` on `écha` with `Profiles.CsCzUtf8`.

1. The parser resolves the bracket's element name against the profile's
   [collation data](LOCALE-COLLATION.md). The compiled group contains one
   bracket atom. A literal list `[ch]` would have two alternative members.
2. The decoder records each scalar boundary in source units. The first
   eligible start for `ch` follows `é`. Its UTF-16 index is 1 and its UTF-8
   byte offset is 2.
3. The bracket consumes two scalars. The group covers the complete sequence.
   A bracket that also accepts `c` can leave both widths available for
   [suffix and capture selection](LOCALE-MATCHING.md).
4. The selected group maps back to `ch` with length 2 in both representations.
   Only the start differs. The locale changes the consuming atom, while the
   input type determines the coordinate system.

See the [locale HOWTO](HOWTO-LOCALES.md) before changing data bindings or
the maximum element width.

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

[Fixed boundaries](REQUIRED-LITERAL-SEARCH.md#anchored-searches) can
limit a search to position zero or require a literal at the end of the
decoded subject. For `(ERROR)$` the entire body has a known position.
For `.*ERROR$` a suffix hit leaves the start to the matcher. Both
use the ordinary capture and selection rules.

For a [required leading bracket](LEADING-BRACKET-SEARCH.md), the search
checks scalar membership before allocating an initial match state.
A candidate that passes still goes through the matcher. Multi-scalar
locale brackets keep their full set of possible widths.

[SearchResult](../src/Internal/Matching/SearchResult.cs) maps matches and
participating captures back to the original source. Unmatched groups retain
their nonparticipating state. Ordinary byte results refer to the supplied
memory. Prepared byte results copy each returned value to protect the snapshot.
The [decoder](INPUT-DECODING.md#compact-source-mapping) uses unit indices
directly up to the first surrogate pair or multibyte UTF-8 character.
From that point it stores the original source boundaries.

## Verification

The [text tests](../tests/Text/DecodedInputTests.cs) exercise the decoder
without compiling a pattern. They cover all byte values, ASCII case pairs,
valid and malformed text, sliced input, cancellation, prepared ownership
and both directions of the boundary map. Existing tests compare the ordinary
and prepared APIs across the five grammars.

The [original manifest](Icod.Expressions-A05-Source-Blobs.txt) still identifies
all 35 extracted files. The [correction ledger](Icod.Expressions-Source-Corrections.json)
records 29 changed entries, including documentation-only changes to the
shared public types and their README. Six original files remain byte-identical.
An in-place correction records a single hash. A move or split lists each
destination and its hash, including any portion retained at the original path.
The [verifier](../tools/VerifySourceManifest.ps1) checks 46 current files and
rejects stale originals, unsafe paths, duplicate destinations and source drift.
The historical comparison still checks the original 35 paths and hashes.

The 13 frozen test files retain their original names and contents. Two
[test-only aliases](../tests/PreparedInputAliases.cs) resolve their internal
prepared-input names. No compatibility types were added to the library.
