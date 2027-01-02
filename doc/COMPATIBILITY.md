# Compatibility and upgrading from alpha.4

This guide compares the [published alpha.4 source](https://github.com/uniblab/Icod.Expressions/tree/v0.1.0-alpha.4)
with [1.0.0](1.0.0-RELEASE.md). The assembly version changes from `0.1.0.0`
to `1.0.0.0` on all three targets. Update any explicit version checks and
review assembly-qualified names stored by your application. The
[1.0 review](BRE-ERE-1.0-AUDIT.md) records the scope of the binary checks.

[Version 1.0.1](1.0.1-RELEASE.md) keeps the 1.0.0 assembly identity, public
API and matching behavior. The same upgrade guidance applies to both packages.

## What changes when you upgrade

All three target frameworks retain the alpha.4 public declarations.
Version 1.0 adds [prepared strings](MATCHING.md#repeated-searches) and
their `Match` and `MatchAsync` extension methods. Existing implementations
of `ICompiledRegularExpression` need no new members.

Some existing names select newer behavior. Check what your application
stores alongside a pattern before upgrading.

| Selection | Alpha.4 | 1.0.0 |
| --- | --- | --- |
| Default strict provider or canonical GNU provider | C | C |
| `Profiles.C` or `Get("POSIX")` | `c-v1` | Same ID |
| `Profiles.CUtf8` or `Get("C.UTF-8")` | `c-utf8-v1`, strict matching | `c-utf8-v2`, strict and GNU matching |
| Current English, German, Turkish and Czech profiles | `scalar-v1`, character queries | `posix-gnu-v1`, character queries and matching |
| `GetById` with a saved alpha.4 identity | Original capabilities | Original capabilities retained |

If reproducibility matters, persist `Profile.Id` when saving the pattern.
It contains the name, data revision and policy revision. On load, use
`Profiles.GetById` with that exact string. An unknown ID raises
`ArgumentException`. Decide explicitly whether your application should ask
for a different policy or reject that configuration. Falling back to C can
change character classes, ranges, matches and captures.

If the intended behavior is to track the current catalog instead, save the
canonical name and use `Profiles.Get`. Compare the capability flags before
requesting strict or GNU matching. A scalar-only ID still permits class
and case queries. Passing it to a compiler raises `NotSupportedException`.

## Existing provider names

| Existing entry point | Guidance |
| --- | --- |
| `Icod.Expressions.Bre.PosixBreRegularExpressionProvider` | Still available. `Icod.Expressions.Bre.Provider` uses the same strict compiler. |
| `Icod.Expressions.Ere.PosixEreRegularExpressionProvider` | Still available. `Icod.Expressions.Ere.Provider` uses the same strict compiler. |
| `GnuBasicRegularExpressionProvider`, `GnuExtendedRegularExpressionProvider`, `GnuEmacsRegularExpressionProvider` | Retain their grammar choices and compatibility defaults. Their parameterless constructors capture the current .NET culture. |
| `Icod.Expressions.Gnu.GnuRegularExpressionProvider` | The default selects C and `GnuRegexProfiles.PosixBasic`. Choose an explicit profile and locale for a specified GNU configuration. |

The long and short strict names denote separate sealed types. Both implement
`IPosixRegularExpressionProvider`. Code that depends on concrete type identity,
reflection or serialization should retain the expected name.

Moving an original GNU call to the canonical API is a semantic choice.
The original providers enforce their own grammar even if `RegularExpressionOptions.Syntax`
names another. For invariant C with those providers, pass
`PosixCLocaleRegularExpressionCharacterClassProvider.Instance` to the constructor.
Before changing families, compare anchors inside a branch, escaped operators,
brackets, newline flags, ignore-case rules and every returned capture.
Use the [dialect guide](DIALECTS.md) and [conformance matrix](POSIX-GNU-CONFORMANCE-MATRIX.md).

## Shared namespaces and assembly identity

This package contains the original `Icod.CommandFramework.RegularExpressions`
contracts and `Icod.CommandFramework.Text` decoding enums. You can import
these namespaces without installing CommandFramework. A project that also
references an assembly defining the same types can encounter ambiguous
symbols or incompatible type identities. Check direct and transitive
references before replacing a library. Namespace aliases for `Bre` and
`Ere` address provider spelling, not duplicate assemblies.

The [bridge design](E03-Compatibility-Bridge.md) and
[compatibility probes](BUILD-AND-TEST.md#compatibility-probes) exercise
historical consumers in temporary builds. They do not redirect or migrate
an application's references. PCRE development is in
[Icod.Expressions.Pcre](https://github.com/uniblab/Icod.Expressions.Pcre).

## Upgrade checklist

1. Keep the original package, pattern text, provider, option overrides,
   locale identity and decoding policy with your regression cases.
2. Compare compile codes and positions, whole-match offsets, group
   participation and original values. Include malformed input, empty
   results, nonzero starts, and a multibyte character before the match.
3. Confirm which offsets are UTF-16 units and which are source bytes.
   Check users of pooled buffers and saved capture slices.
4. Recheck cancellation and configured budgets under realistic loads.
   [Failed-search acceleration](REQUIRED-LITERAL-SEARCH.md) and
   [repetition storage](REPETITION-STORAGE.md) change costs for some
   workloads. They provide no general linear-time guarantee.
5. Restore the intended package in a fresh cache and run the same cases
   on the target runtimes. Check the resolved version in `project.assets.json`.
   Use an [isolated source](BUILD-AND-TEST.md#restore-a-fresh-consumer)
   when testing a locally built package.

## What the repository enforces

The [current API snapshot](Icod.Expressions-Public-API.txt) records the
exported declarations. The [original extraction snapshot](Icod.Expressions-A00-Compiled-API.txt)
protects earlier types and members independently. Package tests inspect
the actual DLLs, target frameworks and manifests. Behavioral differences
remain under [separate qualification](POSIX-GNU-CONFORMANCE-MATRIX.md#accepted-policies-and-deviations).
See [build and test](BUILD-AND-TEST.md) for reproduction steps.
