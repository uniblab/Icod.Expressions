# C-locale case-insensitive matching

The strict BRE and ERE providers qualify ASCII case-insensitive matching in
addition to the existing bracket tests. With `Locale.C`, `IgnoreCase` uses the fixed C-locale
character mappings. Matching retains the original subject and captures. The
returned values preserve letter case, with UTF-16 string indices and source-byte
coordinates unchanged.

The standards authority is [Issue 8 XBD 4.1](https://pubs.opengroup.org/onlinepubs/9799919799/basedefs/V1_chap04.html#tag_04_01),
together with [chapter 9](https://pubs.opengroup.org/onlinepubs/9799919799/basedefs/V1_chap09.html)
and [REG_ICASE and regexec](https://pubs.opengroup.org/onlinepubs/9799919799/functions/regcomp.html).
XBD 4.1 requires case counterparts of matching strings to match under
case-insensitive processing. BRE backreferences participate in that rule.
Their capture values still come from the original input. ERE numeric
backreferences remain unsupported syntax in the strict provider.

## Paired evidence

The [corpus](../tests/Conformance/posix-case-folding.jsonl) contains 98
`standard-required` ASCII C-locale fixtures, comprising 56 BRE and 42 ERE
rows. Each of the 49 pairs has identical inputs and execution options, with
`IgnoreCase` disabled in one row and enabled in the other.

| Coverage | Pairs |
|---|---:|
| Literals, prefix retries, positive lists and classes, collating symbols and equivalence classes | 16 |
| Greedy, nested, exact and empty captures, LF boundaries, execution flags and quoting | 20 |
| BRE references, empty captures and repeated-parent scope | 10 |
| ERE alternative and repeated-capture selection | 3 |

Half-open span arrays include the whole match and every numbered capture.
`[]` means no match, and `[-1,-1]` means an absent capture. Participating empty
captures have equal nonnegative endpoints. The `posix`, `gnu` and `glibc`
columns record their respective expectations independently. The shared fixture
reader rejects missing fields, invalid coordinates, unknown fields, incomplete
pairs, changed inputs between partners and unclassified differences.

Every fixture checks synchronous and asynchronous strings, prepared strings,
raw bytes, UTF-8 and prepared bytes. Assertions verify the original whole-match
and capture values as well as their spans. The GNU tests explicitly select the
C-locale class provider.

The original 232 managed outcomes comprise 196 corpus results, 24 validator cases and
12 additional outcomes. The latter cover all 5,461 strings through length six
over `aAbB` for BRE doubled-string references in both modes, and all 1,365
strings through length five for both dialects' positive alphabet closure.
Their expectations use independent string comparisons and alphabet membership.
Other cases cover UTF-16 and UTF-8 coordinates after an emoji, Turkish current
culture, independent concurrent calls, cancellation, reuse and finite budgets.
These Unicode-coordinate and operational cases are managed-policy checks.
See the [current test requirements](../tests/README.md#current-test-requirements).

## Independent native observations

The existing C oracle passes the host's actual `REG_ICASE`, `REG_NEWLINE`,
`REG_NOTBOL` and `REG_NOTEOL` constants. CI records the glibc version and
requires all 98 observations to match their separate recorded column. The
initial glibc 2.41 comparison has 93 standard agreements and five differences.

| Difference | Rows | Meaning |
|---|---:|---|
| `subpattern-selection` | 2 | Case folding retains the existing ERE capture-ranking difference for `(a\|aa)(a*)` and `(a\|aa)*`. |
| `repeated-capture-scope` | 1 | The native implementation retains an earlier nested BRE capture that is absent from the final parent iteration. |
| `empty-repeated-backreference` | 2 | Native `\(a*\)\{2\}\1` reports no match on `AAA` in both modes. The required final empty repetition supplies an empty reference under the strict contract. |

The GNU managed column records the same five differences from strict POSIX.
The two required-empty-reference outcomes have also been checked against
[pinned Gnulib](GNU-BACKREFERENCE-CONTROL.md#backreferences-to-repeated-captures).
Native observations cannot replace the manually specified standard column.
Changed observations fail for review.

## Supported locale boundary

The strict BRE and ERE providers default to invariant C. The separate
[C.UTF-8 profile](POSIX-C-UTF8.md) is opt-in. In the default profile, portable
qualification covers the documented ASCII cases in the C locale. The
following rules describe managed behavior on the wider input domain.
Changing the caller's current culture does not change the strict providers.

| Operation | Managed behavior |
| --- | --- |
| Literals and BRE backreferences | Compare decoded units exactly. With `IgnoreCase`, only ASCII letter pairs fold. For example, a capture of `éA` can match `éa` but cannot match `Éa`. |
| Ranges | Include the ordinal interval of scalar values and add ASCII counterparts when folding. `[À-Ö]` includes `É` and excludes `é` in both modes. |
| Named classes | All twelve class definitions are ASCII based. Non-ASCII letters, digits and spaces remain outside the corresponding classes. |
| Collating symbols and equivalence | A single decoded scalar is supported, including a supplementary scalar. Multi-scalar entries report `UnsupportedCollatingElement` at the inner opening bracket. |
| Coordinates | Strings use UTF-16 indices. UTF-8 matching returns original byte offsets. Raw byte mode treats each byte as a separate unit from U+0000 through U+00FF. |

No normalization or multi-character case expansion is applied. Precomposed
`é` and the sequence `e` plus U+0301 remain distinct. See the
[decoding contract](INPUT-DECODING.md) for malformed UTF-8 and opaque bytes.

The [locale tests](../tests/Conformance/PosixCaseFoldingTests.Locale.cs) add
47 outcomes, bringing the subset to 279. They cover ordinary and prepared
input, synchronous and asynchronous calls, supplementary scalars, equivalence
sets, ranges, references, multi-scalar diagnostics and the twelve classes
under three current cultures.

The [Linux high-byte oracle](../tools/PosixConformance/high-byte-oracle.c)
separately checks raw bytes 0x80 through 0xFF in the C locale. Each of four
dialect and case-mode combinations tests twelve named classes, two literal
comparisons, two equivalence comparisons and two ranges per byte. BRE adds
matching and differing backreference pairs in each mode. These 9,728 host
observations are separate from the 98 paired ASCII fixtures. They establish
no additional locale or UTF-8 conformance claims.

## Scope and remaining work

All new corpus cases pass the existing engine. No production source, public
API, frozen extraction fixture or correction-ledger changes are needed. Fresh
package consumers check case-insensitive BRE references and ERE capture priority
while preserving source values. The original 214 GNU tests, 35-source manifest,
reviewed source corrections and 44-case parity fixture remain pinned.

This is bounded C-locale qualification. It adds no new conformance claims for
negated lists, non-C locales, multi-character collation, Unicode case folding,
normalization or full-case expansions. Existing bracket classifications remain
in [the bracket contract](POSIX-BRACKETS.md). Additional locale policies
would need separate qualification. Passing these fixtures does not certify
the whole implementation against POSIX.
