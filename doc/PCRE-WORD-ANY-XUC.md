# Native 16-bit ordinary Any and Xuc properties

## Contract

The bounded raw16 and UTF16 executor admits ordinary `\p{Any}`, `\p{Xuc}`
and their negative/property-caret forms, including ordinary class operands,
outer negation, ranges/unions and repetition. Extended-class operands retain
their existing support. All forms use the same property admission and scalar
membership helpers; the matcher reads original word memory throughout.

Any includes every decoded scalar and every raw16 code unit. Negative Any is
empty. Xuc includes `$`, `@`, the grave accent, A0..D7FF and E000..10FFFF.
Raw surrogate units are excluded from Xuc and included in negative Xuc. Strict
UTF16 validates source and the relevant subject window before matching; a
supplementary scalar consumes two units, while raw16 handles its units
individually. UCP and casing do not change these property definitions.

The Xuc surrogate exclusion corrects the shared helper for original raw16
input, including previously admitted extended classes. Byte inputs and valid
UTF scalars cannot reach those surrogate values, so their membership remains
unchanged. No public API, caller option or subject conversion is introduced.

## Native qualification

`PcreWordAnyXucTests` adds 765 focused cases. Boundary and flow fixtures compare
four caller UTF/UCP profiles, native interpreter/JIT paths, every valid caller
start, eight compiled defaults and all 64 call masks. They cover direct/class
negations, special-property caret syntax, NUL/control/ASCII/high/supplementary
boundaries, groups, captures, references, assertions, calls, reset endpoints,
marks, SKIP/COMMIT/PRUNE, repetition, source modes, newline conventions and
NO_START_OPT/NO_DOTSTAR_ANCHOR/NO_AUTO_POSSESS composition.

An exhaustive original-unit corpus compares positive and negative Any/Xuc
membership for **all 65,536 raw16 values** in direct and extended-class forms,
with UCP both off and on. Sixteen
4,096-unit subject blocks retain original values, including isolated
surrogates. Explicit anchoring makes each query test only its supplied start.
A test-only native16 batch entry point compiles once per block and materializes
one independent result per start, including EOF. Separate controls compare
this batch protocol with the existing single-call oracle under raw/strict
modes, compiled defaults and match masks, including split-surrogate errors.
The initial native comparisons failed at Xuc D800 before the helper correction.

Additional controls qualify complete-source validation in comments, quotes,
erased repeats, uncalled definitions and accepted tails; original diagnostic
positions; cancellation/work/length error priority; strict subject windows and
caller boundaries; literal entry; class/source/repeat admission limits;
observed/unobserved exact and exhausted work; complete work traces;
cancellation at each transition and reuse after interruption. Source and
subject slices, owned names/marks/signed capture ranges, concurrent reuse and
an independent byte/word coordinate mapper retain the original-width contract.
Managed resource units remain distinct from native counters.

Positive Any stars reuse the qualified ALLANY source proof. Existing empty
result, dispatch and automatic-possession policies remain independent. The
compiled-EndAnchored ordinary-dot/ACCEPT native host disagreement retains its
uniform diagnostic gate. Selected-return ACCEPT, asserted-only COMMIT, native
resource directives, Turkish casing and code-unit execution retain their
separate gates. Earlier class/source inventories now require uppercase XUC admission, with
separate native-result coverage. Independent resource-directive deferrals
remain required in the new property and star-policy admission tests.

## Package and inventory

Eight new cases bring the required word gate to **131 protocols: 114 native
match/no-match results and 17 diagnostics**, plus two view, six cancellation
and two reuse controls. New cases pin raw Any surrogate matching, raw Xuc
exclusion/negative membership, strict supplementary captures, class negation,
NUL, empty-set failure and signed reset retry. Every earlier package result
remains required after fresh isolated restore on all native hosts.

The four-mode inventory changes only the two Any/Xuc source representatives:
raw16 now has 131 supported, 13 deferred and 8 rejected rows; UTF16 has
132 supported, 14 deferred and 6 rejected rows. This is an admission inventory,
not a claim of general optimizer or public PCRE delivery parity. The reference
remains PCRE.NET 1.6.0 / PCRE2 10.48; see
[provenance](../tests/Pcre/Native/README.md).

## Next increment

Qualify raw16 `\C` execution with original-unit consumption/captures, repeated
and grouped forms, caller starts, controls, resources and package cases. Keep
UTF code-unit execution and split-scalar semantics independent. See the
[inventory](PCRE-FOUR-MODE-ADMISSION.md) and [roadmap](PCRE-ROADMAP-STATUS.md).
