# GNU bracket qualification for language profiles

The GNU [locale factory](LOCALE-PROFILES.md) enables brackets for the
four pinned language profiles. The comparisons below use the public
provider and preserve the distinction between the two native builds.

## Which implementation defines the result?

The [locale plan](LOCALE-SUPPORT-PLAN.md#independent-qualification-and-release-gates)
selects glibc 2.41's GNU API for named-locale collation, recorded as
[policy A15](POSIX-GNU-CONFORMANCE-MATRIX.md#accepted-policies-and-deviations).
We apply all [13 profile names](../tests/Gnu/canonical-profiles.json) to both
native builds, compile with `re_compile_pattern` and collect the original
byte spans from `re_search`. The included Gnulib build has a separate
column for every case. [Managed strict POSIX policy](LOCALE-MATCHING.md)
has its own tests.

The entry point matters even within libc. For Czech `^[[=ch=]]$` on
`CH`, the glibc GNU API under `PosixBasic` returns bytes [0, 2). The
[earlier native BRE probes](../tools/LocaleCollationData/native-probes.tsv)
use `regcomp` and `regexec`. That interface returns no match on this input.
The managed strict primary-weight policy accepts the match independently.
Included Gnulib reports `REG_ECOLLATE` in the GNU API.

## How a bracket consumes input

[The parser](../src/Internal/Parsing/Parser.cs) preserves the type of
each endpoint. The [GNU character policy](../src/Internal/Gnu/LanguageCharacterClasses.cs)
uses directed locale uppercase projection for case-insensitive comparisons.
Folded lower and upper classes use alpha. Native bracket names have 31 bytes
available plus the terminator. The parser reports the original UTF-16
position even when case projection changes the UTF-8 size.

- An explicit symbol can name one ASCII byte or a complete declared
  sequence. The regex spelling is the sequence itself. A multibyte scalar
  such as `é` works as a literal and an ordered equivalence representative,
  while `[[.é.]]` produces `REG_ECOLLATE`.
- Ordered literals and declared sequences use their full collation order.
  Named ASCII endpoints use the single-byte order. The four
  [128-entry reference rows](../tools/GnuLocaleBrackets/ascii.tsv) check
  every rank computed from the ordered ASCII subset. For example, `[a-z]`
  matches `a` and `[[.a.]-[.z.]]` misses it on all four profiles.
- Equivalence compares the entire primary weight vector and the rule
  index. A zero byte-table index excludes both NUL and U+0001 (SOH) from
  this relation. SOH remains a valid explicit symbol and range endpoint.

[The GNU matcher](../src/Internal/Gnu/LanguageBracket.cs) can offer a
single-byte successor and a separate complex successor. On the complex
path a matching multibyte literal or character class consumes one scalar
first. Otherwise symbols, ranges and equivalence use the longest declared
input element at that position, up to three scalars. The matcher complements
each branch separately for negation and emits each distinct width once.
An opaque byte stops lookahead. Input remains unsegmented, and captures
and references retain their original source coordinates.

| Czech pattern | Input | Managed strict | GNU glibc target |
| --- | --- | --- | --- |
| `^[^c]$` | `ch` | No match | Consumes `ch` on the complex branch |
| `^[^[.ch.]]h$` | `ch` | Matches | Matches using the one-byte branch |
| `^[[:alpha:][.ch.]]$` | `ch` | Matches | The class consumes `c`, so the end anchor fails |
| `^[c[.ch.]]h$` | `ch` | Matches | The scalar branch leaves `h` for the suffix |

The relevant reference paths are in
[regcomp.c](https://github.com/bminor/glibc/blob/74f59e9271cbb4071671e5a474e7d4f1622b186f/posix/regcomp.c#L2871-L3078),
[bracket names and equivalence](https://github.com/bminor/glibc/blob/74f59e9271cbb4071671e5a474e7d4f1622b186f/posix/regcomp.c#L3448-L3564),
[regexec.c](https://github.com/bminor/glibc/blob/74f59e9271cbb4071671e5a474e7d4f1622b186f/posix/regexec.c#L3721-L3872)
and [byte-weight lookup](https://github.com/bminor/glibc/blob/74f59e9271cbb4071671e5a474e7d4f1622b186f/locale/weight.h).

## Evidence and counts

[The test subset](../tests/Locales/GnuLocaleBracketTests.cs) adds 76
xUnit outcomes to the [test contract](../packaging/test-results.json).
See the [current inventory](POSIX-GNU-CONFORMANCE-MATRIX.md#managed-tests).
Native observations, inner-loop comparisons and input execution paths
have their own counts.

| Sweep | Per native build | Result |
| --- | ---: | --- |
| 136 cases × 13 syntax names × 4 locales | 7,072 | Managed GNU matches every glibc diagnostic, miss, whole span and returned register in this matrix. Included Gnulib differs from glibc on 2,276. |
| 3,476 element occurrences across four locales × 3 forms under `PosixBasic` | 10,428 | Each explicit symbol, equivalence representative and equal-endpoint range matches its entire source in glibc and managed GNU. Included Gnulib rejects each with `REG_ECOLLATE`. |

The two builds yielded 35,000 observations. The first 22 cases replay
the [earlier inventory](LOCALE-DATA-INVENTORY.md) under every GNU name.
Counts include those replays and aliases. The [UTF-8 inventory](POSIX-GNU-CONFORMANCE-MATRIX.md#gnu-utf-8-comparisons)
separates the two locale groups. The 7,072 glibc outcomes include
2,899 matches, 1,769 misses and 2,404 compilation errors.

| Difference in the 136-case matrix | Count |
| --- | ---: |
| Included Gnulib rejects a glibc match or miss with `REG_ECOLLATE` | 1,482 |
| glibc rejects a pattern accepted by included Gnulib | 164 |
| Both reject with different diagnoses | 12 |
| One matches and one misses | 592 |
| Both match with different byte spans | 26 |

The span differences are Czech `[^x]` and `[^[:upper:]]` on `ch` under
every mask. glibc consumes both bytes and included Gnulib consumes one.
These observations do not imply parity with included Gnulib.

[Cases](../tools/GnuLocaleBrackets/cases.tsv) use UTF-8 fields, with
`hex:` for control bytes. Parentheses denote a group and are escaped for
masks that require it. The [result table](../tools/GnuLocaleBrackets/results.tsv)
groups masks only when all eight native outcomes agree across those masks.
`*` means all 13. `E:` records a compile error, `N` a miss and `M:` a
match with half-open byte spans in register order. Tests also translate
the byte offsets to UTF-16 and check prepared inputs, async calls,
suppression, invalid bytes, nonzero starts, custom separators, finite
budgets and cancellation.

### Independent weight check

The [weight verifier](../tools/GnuLocaleBrackets/VerifyWeights.cs) reads
the pinned multibyte tables and the packaged wide-derived resources
independently. It checks the two zero indexes and verifies in both
directions that each pair of rule and managed group maps to exactly one
pair of rule and byte vector. Every declared weighted entry participates.

| Profile | Weighted scalars and sequences | GNU equivalence classes |
| --- | ---: | ---: |
| en_US.UTF-8 | 51,577 | 37,427 |
| de_DE.UTF-8 | 51,577 | 37,427 |
| tr_TR.UTF-8 | 51,577 | 37,433 |
| cs_CZ.UTF-8 | 51,581 | 37,432 |

This check covers the representation of declared elements. It makes no
claim about all possible regex searches, unassigned characters, arbitrary
locale files or full string sorting.

## Reproduce the observations

Use the [inventory build environment](LOCALE-DATA-INVENTORY.md#reference-identities)
on Debian x64 with glibc `2.41-12+deb13u6`, GCC 14.2, GNU build tools,
jq and the .NET 10 SDK. Set `glibc` to the pinned source checkout and
`gnulib` to a clean checkout of `fb7312fa8d3df29f0ca0678f669b9a5b88a078ec`.
From the repository root run the following commands.

```sh
set -eu
revision=74f59e9271cbb4071671e5a474e7d4f1622b186f
test "$(git -C "$glibc" rev-parse HEAD)" = "$revision"
private=$(mktemp -d)
for name in en_US de_DE tr_TR cs_CZ; do
    I18NPATH="$glibc/localedata" localedef --no-archive --no-warnings=ascii \
        -f "$glibc/localedata/charmaps/UTF-8" -i "$glibc/localedata/locales/$name" \
        "$private/icod_${revision}_$name.UTF-8"
done
sh tools/GnuLocaleBrackets/run.sh "$private" "$gnulib" "$private/results"
```

[The wrapper](../tools/GnuLocaleBrackets/run.sh) builds the same
[inventory oracle](../tools/LocaleInventory/oracle.c) twice, once
with libc and once with `--with-included-regex`. The
[replay](../tools/GnuLocaleBrackets/observe.sh) checks both descriptors,
the source and input hashes, all eight compiled category files, request
identities, the earlier GNU inventory and both checked-in result tables.
Each language pass selects the private locale for compilation and execution.
The final [GNU C.UTF-8 pass](GNU-C-UTF8.md) uses the pinned Debian
`C.utf8` files instead and checks both category hashes before replay.
The output directory retains the raw observations and executable hashes.
Build paths can affect the included binary's hash. No native tool or
system locale is required for managed tests or package execution.

## Related qualification

The subsequent [GNU selection tests](GNU-LOCALE-SELECTION.md) cover
ambiguous repeated and nested captures, backreferences, suppression and
search starts. The same wrapper also replays the [execution flags and
boundaries](GNU-LOCALE-EXECUTION.md). Separate [managed input tests](LOCALE-INPUT.md)
cover malformed bytes within and around collating elements. The
[operation tests](LOCALE-OPERATIONS.md) include failed bracket probes
and cancellation between two eligible widths. The [quoted-letter
comparison](GNU-LOCALE-QUOTED.md) records the A10 decision. The
[package checks](LOCALE-PACKAGE.md) verify public selection after restore.
