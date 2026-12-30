# Strict named-locale matching foundation

This implements step 4 of the [locale plan](LOCALE-SUPPORT-PLAN.md#delivery-order)
on an **internal qualification path** for the four language profiles. The
[scalar data](LOCALE-PROFILES.md) and [collation tables](LOCALE-COLLATION.md)
are unchanged. Public strict and GNU factories still reject these profiles;
the published IDs, capability flags, public API, default C and qualified
C.UTF-8 behavior, and package version remain unchanged.

## Matching policy

The language-character adapter supplies the selected profile's scalar classes,
word membership and symmetric transitive simple-case families to the shared
literal, dot, bracket, prefix and BRE backreference paths. It does not
pretend that the old scalar collation comparison interface can implement
language ranges or equivalences. The internal compiler selects the existing
strict BRE/ERE parser and capture selector with the language bracket node;
no GNU syntax or register policy changes.

| Construct | Strict internal behavior |
| --- | --- |
| Literal, dot, ordinary bracket member, named class | One decoded unit, under the existing strict scalar rules. |
| Named collating symbol | Its complete declared scalar sequence; ignore-case compares corresponding scalar families. |
| Equivalence | All declared elements with the representative's full first-level weight-vector identity, then component-wise simple-case closure. The stored native rule index is not part of this strict policy. |
| Range | All declared elements with positions in the original inclusive regex collation interval, then component-wise case closure. No folded endpoint reorder, undefined-weight fallback or whole-string comparison. |
| Positive list | Emit each eligible width (1, 2 or 3) once at a position, even when several members accept that width. |
| Negated list | Invert only scalar membership and consume one unit. A multi-scalar symbol does not exclude its first scalar. The existing opaque-unit and LF policies apply. |
| Repetition/capture | One bracket occurrence counts as one repetition; the full consumed span is recorded. |

The engine does not globally segment the subject, impose local longest
contractions or normalize text. A shorter bracket transition may allow a
suffix or backreference to match when a longer one fails. A contraction
does not change ordinary literal, class, or dot width. Unordered valid
scalars can match literal members but cannot match an ordered range or
declared equivalence set unless case closure finds a declared counterpart.

For example, in Czech, `[c[.ch.]]` on `ch` offers widths 1 and 2.
The complete unanchored bracket match selects `ch`, whereas
`^[c[.ch.]]h$` must use the shorter transition. All three widths may coexist:
the pinned common table declares both the two- and three-scalar Kannada
sequences U+0CC6 U+0CC2 and U+0CC6 U+0CC2 U+0CD5. An ordinary U+0CC6 member
makes the one-scalar path eligible as well.

The existing shared selectors compare complete candidate spans and histories,
not the count of collating elements or the local traversal order. BRE
backreferences compare the original captured units by literal equality
(with the selected simple-case policy when enabled), not primary weights:
an equivalence capture of `e` does not permit a subsequent `é` to satisfy
a case-sensitive backreference.

## Bounded traversal and source coordinates

The immutable table now indexes contractions by scalar tuple as well as
their exact accepted spelling. It uses no per-probe string creation or
scan of the 50,711 scalar entries. At most three input units are considered
per bracket start. For ranges and equivalences, case closure explores the
input scalar families against the declared table, rather than materializing
an expanded set or scanning the entire locale. Each family has at most
four members: a three-scalar candidate has at most 64 complete variants.
Direct symbols compare corresponding scalar families without requiring
a separately declared folded spelling.

Width attempts, term examinations, direct symbol comparisons, case traversal
steps, declared membership lookups and emitted transitions use the existing
per-search state counter (which also checks cancellation). Each recursive
case walk has depth at most three; scratch scalar storage is stack allocated.
Finite-budget searches retain the existing no-prefix-skip accounting.
There is no new claim of a linear overall search, a hard heap bound or native
GNU matching parity. The shared sequence and repetition engines still have
potentially ambiguous paths, and the public locale gate remains in place.

Opaque preserved bytes never participate in a positive collation sequence:
a candidate cannot cross one, even if its stored scalar value happens to
coincide with a valid rune. Negated brackets continue to consume an opaque
unit; real LF is excluded under the existing newline-sensitive policy. Replaced input
units remain ordinary scalars. The same decoded input can be searched from
any valid boundary; neither a compiled locale nor a prepared input caches
a segmentation. Original UTF-16 coordinates, source-byte coordinates and
capture values remain authoritative, including when a bracket consumes
multiple scalars. Raw-byte interpretation remains independently selected.

## Qualification

The new 30 managed outcomes test the internal compiler through the existing
string, byte and prepared-input search paths. For both strict grammars and
all four profiles, they iterate every declared sequence occurrence from
the independent source inventory, testing explicit symbols, equivalence
representatives and equal-endpoint ranges with and without case closure.
This is 3,476 occurrences per grammar, not 3,476 xUnit outcomes. Additional
fixtures exercise:

- Simultaneous one-, two- and three-unit transitions and duplicate members.
- Shorter-path survival, repetition count, greedy/shortest selection and
  capture histories; multi-scalar BRE backreferences and suppression.
- Accent/primary membership versus ordinary equality, Turkish I case
  separation, original Czech regex sequence order and unknown scalars.
- Literal-prefix retries, exact and nonzero starts, ordinary and prepared
  UTF-16 and byte offsets, raw bytes, opaque boundaries and LF exclusion.
- Failed-candidate resource accounting and cancellation; the existing
  public capability-rejection tests remain in force.

This checkpoint raised the historical inventory to 16,073 outcomes across 48
subsets. The subsequent [selection and resource checkpoint](LOCALE-QUALIFICATION.md)
raises the current inventory to 16,098 across 49 subsets. These
tests implement the documented strict managed choices, not a claim that
all native GNU interfaces return the same result. The native observations
from the earlier data/parser checkpoints retain their scope.

## Preliminary cost observations

A local Linux x64 .NET 10.0.16 Staging-library probe on an Intel Xeon
Platinum 8573C, with two .NET logical processors, measured the first
construction of each language adapter (in this order). Allocation is the
current-thread allocated-byte delta; retained bytes are the difference
between forced-GC managed heap readings, not process RSS or peak live memory.
The English first access includes cold initialization and JIT effects.

| Profile | First access (ms) | Allocated bytes | Retained heap delta (bytes) |
| --- | ---: | ---: | ---: |
| en_US.UTF-8 | 369.17 | 20,040,240 | 8,796,472 |
| de_DE.UTF-8 (shared table) | <0.01 | 72 | 72 |
| tr_TR.UTF-8 | 293.95 | 18,538,360 | 7,295,024 |
| cs_CZ.UTF-8 | 173.28 | 18,539,664 | 7,295,664 |

For a prepared UTF-8 subject of 200 repetitions of ch and the ambiguous
Czech pattern `^([ch[.ch.]])+z$`, three cancellation requests made after
a 20 ms delay were observed after 14.796, 1.056 and 2.216 ms respectively
(measured from the issuing thread immediately before cancellation to
the caught exception). The probe did not run to completion or measure peak
search memory. These are exploratory single-host observations, not a
portable threshold or a full resource qualification. The expanded lookup
representation is materially larger than the 61,108-byte compressed data;
compact initialization/retention and representative nested-search cost
measurement remain release-gate work.

## Remaining qualification

See the [subsequent strict selection and resource checkpoint](LOCALE-QUALIFICATION.md)
for expanded evidence. Continue with broader resource measurements and
GNU-specific collation parsing and matching policy,
all thirteen canonical GNU compositions, and release gates from the plan.
In particular the glibc wide/byte weight-rule distinction and included
Gnulib's lack of multiscalar collation must not be silently treated as
strict equality. Only after the remaining gates pass should a subsequent
PR enable the corresponding public capabilities.
