# GNU C.UTF-8

Use `GnuRegularExpressionProvider.ForLocale(Profiles.CUtf8)` to select
Unicode character classes with GNU syntax. The default remains invariant
C. The [thirteen canonical profiles](GNU-PREDEFINED-PROFILES.md) keep
their syntax masks. The locale determines character and bracket behavior.

```csharp
using Icod.Expressions.Gnu;
using Icod.Expressions.Locales;

var gnu = GnuRegularExpressionProvider.ForLocale( Profiles.CUtf8 );
var options = GnuRegexProfiles.PosixBasic with { IgnoreCase = true };
var expression = gnu.Compile( @"^\(i\)\1$", options ).Expression!;
var text = expression.Match( "ıi" ).Match!;             // UTF-16 [0, 2), group 1 [0, 1)
var bytes = expression.Match( "ıi"u8.ToArray() ).Match!; // UTF-8 [0, 3), group 1 [0, 2)
```

The original dotless `ı` occupies two bytes. Both letters map to `I` for
comparison. The capture retains the original `ı` and the backreference
consumes one byte. Prepared input and asynchronous searches use the
same source coordinates.

## Identity and comparison

`Profiles.CUtf8`, `Profiles.Get("C.UTF-8")` and `Profiles.Get("C.utf8")`
select `c-utf8-v2`. The previous full ID ending in `+c-utf8-v1` remains
available through [exact ID lookup](LOCALE-PROFILES.md#catalog-and-identity).
It preserves strict matching and raises `NotSupportedException` at GNU
provider construction. Both versions use the same pinned glibc 2.41
Unicode 16.0.0 scalar data. Neither requires a native locale at run time.

| Example | GNU C.UTF-8 | [Strict C.UTF-8](POSIX-C-UTF8.md) |
| --- | --- | --- |
| `[[:alpha:]]` on `é` | Match | Match |
| `[[:combining:]]`, `[[:combining_level3:]]` | Invalid class when class recognition is enabled | Recognized |
| `k` on `K` with case ignored | Miss | Match |
| `i` on `İ` with case ignored | Miss | Match |
| `[a-z]` on `ı` or `ſ` with case ignored | Match | Match |
| `[é]` on `é` | Match | Match |
| `[À-ÿ]`, `[[.é.]]`, `[[=é=]]` | Unsupported collating element | Valid scalar constructs |
| `[[.ch.]]` | Unsupported collating element | Unsupported collating element |

GNU uses directed single-scalar uppercase mappings for folded literals,
brackets and backreferences. The twelve standard classes use pinned data.
Folded `lower` and `upper` use `alpha`. Word tests use `alnum` and underscore.
There is no normalization, full case expansion or language-specific collation.

Range endpoints must fit in one ASCII byte after any case projection.
A collating symbol or equivalence name must project to one non-NUL ASCII
byte. A literal NUL can still be a range endpoint. Folded `[[.ſ.]]` is valid
because the projected name is `S`. Native bracket name storage allows 31
bytes plus its terminator. Diagnostics report the original UTF-16 pattern
index. Ordinary multibyte literals remain valid inside and outside lists.

## Native evidence

The [GNU locale reference](GNU-LOCALE-BRACKETS.md#which-implementation-defines-the-result)
is the glibc 2.41 GNU regex API. The second build uses the pinned included
Gnulib regex. Each count includes all thirteen syntax names, including
aliases. Rejections count as observations. The final three corpora run
both with registers and with `RE_NO_SUB` on each build.

| Result table | Requests per build and mode | Capture modes | Observations across both builds |
| --- | ---: | ---: | ---: |
| [Brackets](../tools/GnuCUtf8/brackets.tsv) | 2,704 | 1 | 5,408 |
| [Selection](../tools/GnuCUtf8/selection.tsv) | 65,026 | 2 | 260,104 |
| [Execution](../tools/GnuCUtf8/execution.tsv) | 95,056 | 2 | 380,224 |
| [Quoted letters](../tools/GnuCUtf8/quoted.tsv) | 9,152 | 2 | 36,608 |
| **Total** | | | **682,344** |

The bracket matrix combines [136 common cases](../tools/GnuLocaleBrackets/cases.tsv)
and [72 C.UTF-8 cases](../tools/GnuCUtf8/cases.tsv), including the twelve
standard classes and their complements with folding on and off. glibc
reports 1,105 matches, 558 misses and 1,041 rejections. The two builds
differ in eight range cases across all thirteen profile names, or 104 results.
For example, glibc rejects `[À-ÿ]` with `REG_ECOLLATE` while included Gnulib
matches the two bytes of `é`. Managed GNU follows glibc for these endpoints
under [policy A15](POSIX-GNU-CONFORMANCE-MATRIX.md#accepted-policies-and-deviations).

For the other three corpora, the two builds agree byte for byte within
each mode. The [managed policies](POSIX-GNU-CONFORMANCE-MATRIX.md#accepted-policies-and-deviations)
still apply independently.

- **Selection (A8 and A9)**. Of 65,026 ordinary requests, 10,655 match,
  13,421 miss and 40,950 reject unsupported elements. The fixtures retain
  66 results with incomplete or reversed registers. Managed captures use
  [complete spans](GNU-CAPTURE-RESULTS.md#complete-span-normalization).
  Native suppression admits 8,536 additional matches. Managed suppression
  keeps the ordinary search result and omits numbered captures.
- **Execution (A10)**. The [flag and boundary tests](GNU-LOCALE-EXECUTION.md)
  include forward and exact searches at scalar boundaries. Of 95,056
  ordinary requests, 33,766 match, 54,634 miss and 6,656 reject unsupported
  names. In 336 requests the managed folded literal policy matches a disabled
  lowercase operator that native search misses.
- **Quoted letters (A10)**. The [original spelling](GNU-LOCALE-QUOTED.md)
  determines whether a letter is an operator. Per build and mode, managed
  matching adds 611 ordinary quoted lowercase hits and 14 disabled-operator
  literal hits. Only native matches 22 cases by interpreting folded `\ſ`
  as `\S`.

These are bounded comparisons. The [input tests](LOCALE-INPUT.md) separately
check raw bytes, malformed UTF-8, isolated UTF-16 surrogates, prepared input
and original values. The [C.UTF-8 tests](../tests/Locales/GnuCUtf8Tests.cs)
also check start offsets, state limits and cancellation. Those checks and
the [restored package tests](LOCALE-PACKAGE.md) use managed expectations.

## Reproduction

Run the [native build procedure](GNU-LOCALE-BRACKETS.md#reproduce-the-observations)
on Debian x86-64 with glibc `2.41-12+deb13u6`. Its final
[replay](../tools/GnuCUtf8/observe.sh) uses `LOCPATH=/usr/lib/locale` and
the `C.utf8` directory. It verifies both `LC_CTYPE` and `LC_COLLATE` hashes
before reusing the checked request streams. It compares request identities
and preserves both native columns. The wrapper compares the four tables
with the checkout. The `C` locale field in these tables is the prefix of
`C.UTF-8`. The original language tables keep their four-locale wildcard.

The managed suite reads the embedded fixtures without native tools.

```sh
dotnet test tests/Icod.Expressions.Tests.csproj -c Staging -f net10.0 \
  --filter 'FullyQualifiedName~GnuCUtf8Tests|FullyQualifiedName~GnuLocaleSelectionTests|FullyQualifiedName~GnuLocaleExecutionTests|FullyQualifiedName~GnuLocaleQuotedTests|FullyQualifiedName~LocaleInputTests'
```
