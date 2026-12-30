# GNU capture selection in named UTF-8 locales

The [internal GNU compiler](../src/Internal/Gnu/Compiler.cs) now has
capture and backreference qualification for `en_US.UTF-8`, `de_DE.UTF-8`,
`tr_TR.UTF-8` and `cs_CZ.UTF-8`. It uses the same four pinned profiles as
the [bracket tests](GNU-LOCALE-BRACKETS.md). All public language-profile
compilers remain disabled. This checkpoint changes no engine behavior.

## What the comparisons establish

The reference target for GNU named-locale matching is glibc 2.41.
[Included Gnulib](LOCALE-DATA-INVENTORY.md#reference-identities) is a
second, independently recorded build. The [strict POSIX selection
tests](LOCALE-QUALIFICATION.md) retain their own expectations.

Each native build received 260,104 searches with ordinary registers and
the same searches with `RE_NO_SUB`. Each request identifies a pattern,
a complete subject, a syntax mask, a locale, an original byte start and
either forward or exact search. The two builds and two modes give
**1,040,416 native observations**. The counts include aliases and repeated
compilation failures. They are separate from the earlier C/C.UTF-8 and
[GNU bracket](GNU-LOCALE-BRACKETS.md#evidence-and-counts) inventories.

| Language | glibc matches | Misses | Rejected | Raw registers requiring complete spans |
| --- | ---: | ---: | ---: | ---: |
| en_US.UTF-8 | 25,555 | 22,519 | 16,952 | 77 |
| de_DE.UTF-8 | 25,555 | 22,519 | 16,952 | 77 |
| tr_TR.UTF-8 | 25,588 | 22,486 | 16,952 | 77 |
| cs_CZ.UTF-8 | 37,336 | 27,690 | 0 | 77 |
| Total | 114,034 | 95,214 | 50,856 | 308 |

The managed GNU path agrees with all ordinary glibc compilation outcomes,
misses and whole matches in this corpus. Every complete register agrees.
The 308 exceptions in the final column are a subset of the matches.
They follow the existing [complete-span policy](GNU-CAPTURE-RESULTS.md#complete-span-normalization).

### Incomplete registers

Seven directed probes trigger that policy under all 11 reference-enabled
masks in all four locales. They cover nested nullable captures, one and
two enclosing groups, an outer reference, a nonzero start, mixed-width
characters and a repeated multi-scalar symbol. The tests specify both
the raw byte registers and the expected managed spans literally. No
native end is clamped or converted into a nonparticipating group.

For example, search at byte 4 of `😀𐐨é𐐨é` with `((é*𐐨*){2,}\2)` in
GNU PosixExtended. The reference consumes the preceding `é𐐨`. The
matching sequence starts immediately after the four-byte prefix.

| Result | Native byte pair | Managed UTF-8 span | Managed UTF-16 span |
| --- | --- | --- | --- |
| Whole | (4, 16) | [4, 16) | [2, 8) |
| Group 1 | (4, 3) | [4, 16) | [2, 8) |
| Group 2 | (4, 3) | [8, 14) | [4, 7) |

A second example, `^((é*)*)\1$` on `éééé`, returns (0, -1) for both
native groups. Both managed groups contain the first `éé`. A genuine
absent group retains (-1, -1), while an empty participating group keeps
two equal nonnegative offsets.

### Suppression and the included build

Each native build returns a match under `RE_NO_SUB` on 34,144 searches
that miss with ordinary registers. These occur in the two empty-copy
interval probes and the four variable-interval sweep families. For
example, `(é*){2}\1` on `ééé` misses with registers and returns [0, 0)
without them. Managed suppression preserves ordinary matching and
reference evaluation, then omits the public groups.

The included implementation differs from glibc on 113,133 searches per
mode. It rejects 112,944 additional requests with `REG_ECOLLATE`.
The remaining 189 are misses where glibc matches. Four accent range or
equivalence cases account for 176 and Czech `^([^c])*$` on `chch`
accounts for 13. No extra managed compatibility mode is introduced.

## Coverage and reproducibility

- [100 directed cases](../tools/GnuLocaleSelection/cases.tsv) run in
  all 52 language and syntax combinations. They test nested and repeated
  groups, overlapping widths, empty and absent groups, aliases, suffixes,
  consecutive and later references, case projection, and nonzero starts.
  The tests verify source values and UTF-16 and UTF-8 coordinates with
  captures enabled and suppressed on ordinary, prepared and async paths.
- [19 pattern families](../tools/GnuLocaleSelection/families.tsv) run
  against every subject of length zero through four over each family's
  two-character alphabet. The 31 subjects have 129 scalar boundaries in
  total. Forward and exact searches at each boundary give 258 requests
  per family and 254,904 across all combinations. Inputs include `L·`,
  Czech `ch` and the two multibyte letters `é` and `β`. The managed
  sweep checks ordinary UTF-8 and suppressed prepared UTF-8 results.
- The [managed tests](../tests/Locales/GnuLocaleSelectionTests.cs) also
  check raw and malformed input, cancellation, finite work limits and
  concurrent folded references on shared prepared input. They add 109
  xUnit outcomes to the [test contract](../packaging/test-results.json),
  for a total of 16,283 per runtime across 51 subsets.

Use the [bracket reproduction commands](GNU-LOCALE-BRACKETS.md#reproduce-the-observations).
The same wrapper now builds the [selection runner](../tools/GnuLocaleSelection/oracle.c)
twice from the same source and checks the included `rpl_re_search` and
libc `re_search` symbols. The [replay script](../tools/GnuLocaleSelection/observe.sh)
verifies both private locale categories and the pinned syntax definitions.
The output's `selection` directory retains the actual requests, both raw
transcripts per locale, executable hashes and the compact table.

[Request generation](../tools/GnuLocaleSelection/requests.awk) uses the
canonical group, interval and bar spellings. The controls for Awk,
PosixMinimalExtended and PosixMinimalBasic preserve their literal syntax.
The runner uses `re_search` with a zero range for exact search. With
`RE_NO_SUB` it measures the whole length using `re_match` at the returned
start. It keeps all input before the start and leaves newline anchoring off.

The [result table](../tools/GnuLocaleSelection/results.tsv) has four
native columns in half-open byte coordinates. `*` covers every name
and `!` excludes the listed names. `N` denotes a miss, `E:` a diagnostic
and `M:` the whole span followed by each register. The
[collector](../tools/GnuLocaleSelection/collect.awk) stores the forward
row for each generated subject. Before it discards any other row, it
checks the native result against the corresponding suffix row with all
participating offsets translated back to source bytes. An exact search
must miss if the forward result starts later. This compression applies
only to these unanchored families. Directed cases retain their original
starts and raw register pairs. [Grouping](../tools/GnuLocaleSelection/group.awk)
combines rows only when all four native columns agree.

## Remaining boundaries

These are bounded comparisons. They do not establish parity for every
pattern, length or locale. The [execution tests](GNU-LOCALE-EXECUTION.md)
extend the comparison to line and word boundaries and execution flags.
They also check custom logical separators against managed expectations.
The [managed input tests](LOCALE-INPUT.md) cover malformed subjects,
capture values and references with unequal byte widths.
The [operation tests](LOCALE-OPERATIONS.md) compare suppression off and on
under finite limits and concurrent reuse. Platform and package evidence
and a capability review remain [release gates](LOCALE-SUPPORT-PLAN.md#independent-qualification-and-release-gates).
