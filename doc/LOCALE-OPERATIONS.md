# Work limits, cancellation and concurrent locale searches

The [operation tests](../tests/Locales/LocaleOperationTests.cs) exercise
internal matching with `en_US.UTF-8`, `de_DE.UTF-8`, `tr_TR.UTF-8` and
`cs_CZ.UTF-8`. They cover strict BRE and ERE and all thirteen canonical GNU
configurations, including aliases. Work limits and cancellation are managed
API contracts. These checks leave the native comparison counts and public
locale capabilities unchanged.

## How the budget is spent

One search shares a finite budget across its candidate starts. A completed
miss has `IsSuccess` set to true and no match. Exceeding the limit returns
`MatchResourceLimitExceeded` with no match, even if a shorter candidate has
already succeeded. Copying, decoding and preparing the subject take place
outside this budget.

| Search | Strict BRE and ERE | GNU |
| --- | --- | --- |
| Literal `z` in `ééz` | Four units cover three starts and one successful transition. | One unit covers the successful transition. Failed literal comparisons incur no separate start charge. |
| The same search starting exactly at the first `é` | One unit permits a completed miss. | The miss also completes with a limit of one. |
| `[[.L·.]]` in `L·` | Eight units cover the root, two widths, two term probes, two scalar comparisons and the successor. | Six units cover bracket entry, the ASCII probe, lookahead, element lookup, the complex probe and the successor. |

These are regression checks of the current [strict](POSIX-WORK-LIMITS.md)
and [GNU](GNU-REGEX-CONTRACT.md) paths. A state count depends on the
compiled pattern and matching algorithm. It provides no time or heap bound.
Folded symbol, equivalence and range probes also spend work on failed
candidates. A limit of 64 is insufficient to search through 80 preceding
`x` characters. The same compiled expression succeeds when started at the
element and completes a miss when restricted to the first position.

## Captures and source widths

The list `[L[.L·.]]` permits both the scalar `L` and the element `L·`.
For each limit from 1 through 64 the tests capture that list and require
a matching suffix. Strict BRE and eleven GNU configurations use a
backreference. Awk and PosixMinimalExtended interpret the escaped digit
literally. Strict ERE uses the explicit element as its suffix.

The test requires a transition from failure to success within that range.
It checks the whole span and group 1 independently, rejects any later
regression to failure, and requires the same threshold with captures
suppressed. String and raw-byte forms of `L·` occupy two source positions.
UTF-8 occupies three bytes. The tests compare ordinary and prepared
strings, ordinary and prepared byte inputs, and synchronous and asynchronous
calls where available. A separate compile probe checks that the group
exceeding the nesting limit reports its original UTF-16 position after a
supplementary character and a collating element.

## Cancellation and reuse

Pre-cancelled calls must throw `OperationCanceledException` carrying the
caller's token. The checks cover pattern parsing, malformed UTF-8 under
the throw policy, invalid start positions and exhausted budgets.

To exercise cancellation during matching, the test advances the actual
bracket iterator until the first width succeeds. It cancels before asking
for the second width and requires that request to throw. A fresh search
over the same node and decoded input returns both widths. This checks a
specific cancellation point without depending on a timer. The earlier
[strict measurements](LOCALE-QUALIFICATION.md) cover latency separately.

For each syntax, 40 tasks share prepared subjects across the four locales
and both capture modes. Five tasks use each compiled expression. They mix
successful searches, exact starts, misses, exhausted limits, cancellation
and retries. After 80 capital `I` characters, the subject ends in `iL·IL·`.
A folded `I` followed by the element matches the first suffix candidate
in English, German and Czech. Turkish must skip to the second. The tasks
check that one call cannot consume another call's budget or change its
case policy, captures or source coordinates.

## Reproduction

The [test contract](../packaging/test-results.json) counts five methods
over 60 syntax and locale combinations plus 15 concurrent tests. This adds
315 outcomes per runtime. The loops over limits and tasks are internal to
those outcomes.

```sh
for tfm in net8.0 net9.0 net10.0
do
  dotnet test tests/Icod.Expressions.Tests.csproj -c Staging -f "$tfm" \
    --filter FullyQualifiedName~LocaleOperationTests || exit 1
done
```

These are bounded checks of selected patterns and task interleavings.
The [release plan](LOCALE-SUPPORT-PLAN.md#independent-qualification-and-release-gates)
still requires platform, package and capability evidence before public
enablement. The [quoted-letter comparison](GNU-LOCALE-QUOTED.md)
records the case-folding decision separately.
