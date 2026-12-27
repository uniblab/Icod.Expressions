# Icod.Expressions 0.1.0-alpha.3

This prerelease delivers the GNU/POSIX regular-expression library after PCRE
was moved to [Icod.Expressions.Pcre](https://github.com/uniblab/Icod.Expressions.Pcre).
It targets .NET 8, 9 and 10 with C# 13. It remains an alpha with bounded
qualification, rather than a claim of complete POSIX or GNU conformance.

## Changes since alpha.2

- Added public strict BRE and ERE providers with C-locale classification,
  POSIX anchor and capture selection, repeated-capture scope, execution flags,
  capture suppression, and Issue 8 shortest ERE repetitions and `Minimal`.
- Added the first-class GNU API: `GnuRegularExpressionProvider`,
  `IGnuRegularExpressionProvider`, immutable `GnuRegexOptions` and
  `GnuRegexProfiles`. All 13 pinned Gnulib macro names, including aliases,
  have exact compositions and bounded native qualification. Independent
  controls cover all 23 required public syntax policies.
- Corrected [GNU backreference validation](GNU-BACKREFERENCE-CONTROL.md) in
  both the canonical and inherited providers. A reference to a group defined
  only in a sibling alternative now fails during compilation.
- Corrected prefix optimization and strict parsing/matching behavior while
  retaining the legacy GNU defaults and frozen extraction checks. Ordinary
  prefix retries now reuse one decoded input; capture-history work remains
  bounded and participates in cancellation and resource accounting.
- Added classified anchor, capture, bracket, grammar, execution, case-handling,
  capture-result and malformed-pattern evidence. The new 189-case diagnostic
  matrix separates required errors from undefined, unspecified and managed
  policies, and checks native error names independently.
- Restored full PR, main and release validation across Linux, Windows and macOS,
  x64 and ARM64. Every validation host builds and tests .NET 8, 9 and 10 and
  exercises a fresh consumer of the exact candidate package.

## Public scope and compatibility

The inherited GNU providers and shared regex/text types retain their
`Icod.CommandFramework.RegularExpressions` and `Icod.CommandFramework.Text`
namespaces. The new [GNU API](GNU-REGEX-CONTRACT.md) uses `Icod.Expressions.Gnu`;
strict [BRE and ERE providers](POSIX-PROVIDERS.md) use `Icod.Expressions.Bre`,
`Icod.Expressions.Ere` and `Icod.Expressions.Posix`. Existing public declarations
remain covered by the historical API preservation gate and current snapshot.

String, authoritative raw-byte and UTF-8 matching retain original values and
source offsets, with prepared input, async calls, cancellation and finite work
budgets. Unicode decoding/source policies are managed contracts; they do not
establish general Unicode POSIX conformance.

PCRE implementation, tests and tooling are no longer included in this package.
The PCRE assembly is developed separately and is not a dependency or public
PCRE API of this release. Existing CommandFramework consumers still need an
explicit migration/type-identity plan before referencing both assemblies'
duplicate names. No consumer migration or production-source retirement is
implied by this release.

## Qualification and retained limits

The release candidate requires **10,120 passing outcomes per target runtime**,
including the original 214 frozen tests, 44-case extraction parity and the new
443-outcome [diagnostic subset](POSIX-DIAGNOSTICS.md). The pinned GNU native job
checks 19 corpora, 6,474 observations and 13 actual macro compositions. The
Linux POSIX oracle verifies separate native observations, including all 189
diagnostic cases and 131 named errors. macOS supplies additional native Issue 8
shortest evidence. Candidate package consumers use an isolated feed on every
host/runtime. Successful PR checks are candidate evidence; publishing still
requires the exact merged main commit's checks.

Remaining work includes broader mixed shortest/greedy nesting, qualification
beyond ASCII/C locale, general locale collation and multi-scalar collating
elements. `RE_NO_POSIX_BACKTRACKING` first-success selection remains deferred.
The supported profiles and fixture sets do not exhaust every malformed
pattern, GNU composition, Unicode case mapping or resource-sensitive shape.
Native behavior is an observation, never the POSIX authority.

The [publish procedure](ALPHA-3-PUBLISH.md) requires exact-commit main,
compatibility and Release validation before the `v0.1.0-alpha.3` tag. Tag
publication creates an immutable NuGet/GitHub package and a GitHub prerelease
with the nupkg and SHA256SUMS. The older [alpha.2 notes](ALPHA-2-RELEASE.md)
and publication documents remain historical records.
