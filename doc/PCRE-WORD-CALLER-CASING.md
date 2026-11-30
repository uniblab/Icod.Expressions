# Word caller casing and audit closure

## Contract

The existing internal word options Caseless and CaselessRestricted initialize
the shared lexical state. Qualification now passes CASELESS (0x00000008) and
extra-context CASELESS_RESTRICT (0x00000080) directly to pinned PCRE2-16,
including literal compilation. No source translation supplies the caller
settings. Restriction alone does not enable caseless matching. With Unicode
casing, it prevents folds between ASCII and non-ASCII, including K/Kelvin sign
and S/long s; ASCII K/k and non-ASCII sigma/final sigma retain their folds.
Raw16 without UCP retains its width-specific ASCII casing. UTF16 consumes
supplementary scalars and reports original UTF16 unit coordinates.

Source CASELESS_RESTRICT, local r/i scopes, negative options and reset scopes
retain their native lexical effects. Literal entry accepts restricted casing
and treats source directives and inline options as text. UCP and the other
thirty qualified literal conflicts retain InvalidSyntax at offset zero,
including malformed source. Whole-source/subject strict validation, sliced
subjects, names, successful labels, cancellation and managed work limits
retain their existing contracts.

No production source, public API, native ABI, dependencies, frozen fixtures,
resource ceilings or workflow topology changes are required. The seven
native test helpers append optional context arguments while preserving
earlier positional meanings; the every-start helper additionally appends
caller caseless. The package reference passes the actual caller extra bit.

## Qualification

[PcreWordCallerCasePolicyTests](../tests/Pcre/PcreWordCallerCasePolicyTests.cs)
contains 1,016 cases, including 928 regex combinations and 56 literal cases.

- Regex fixtures cross four caller UTF/UCP modes, four casing/restriction
  combinations and JIT/interpreter dispatch. At every valid original start,
  eight compiled defaults and all 64 call masks compare status, full capture
  vectors, unset groups, names and successful MARK. Literals additionally
  compose newline/BSR contexts, FirstLine and NoStartOptimize.
- Literals, ordinary/negated/range classes, Unicode properties, Perl/UTS
  algebra, quoting, source UTF/UCP and restricted-casing directives, lexical
  resets, references, lookarounds, calls, COMMIT/PRUNE and named SKIP retain
  native outcomes. Capture and label identities retain exact spelling.
- K, long s and sigma exhaust all 65,536 raw units under the eight
  caller casing/restriction/UCP combinations: 1,572,864 anchored comparisons.
  Supplementary folds have strict UTF controls.
- Seven helper protocols agree at single, row, every-start and combined
  start/policy entry. Strict UTF errors retain original positions and native
  -24/-25/-26 distinctions. Native literal conflict 192/0 remains separate
  from the managed owning diagnostic.
- Exact/exhausted work, cancellation at each charged step, reuse, owned source,
  concurrent sliced subjects and durable captures retain their contracts.
  An independent scalar coordinate map compares common byte/word UTF fixtures.

## Package delivery and remaining work

Sixteen new protocols cover direct caller casing, restriction, accepted
literal settings, local/source resets, references, scalar/class folds and
retained syntax, UTF and admission failures. The gate requires **347 word
protocols: 272 native match/no-match results and 75 diagnostics**, plus two
views, six cancellation and two reuse controls. All 38 distinct PCRE package
records remain required. PR validation compiles and tests only net8.0 on
Linux x64 using the pinned Ubuntu 24.04 host.

The bounded caller/source audit is complete for the exposed word settings in
the 55-row [four-mode inventory](PCRE-FOUR-MODE-ADMISSION.md). This closes the
caller qualification sequence, not general PCRE parity or public delivery.
Turkish casing, surrogate escapes, tolerant UTF16, UTF code-unit execution,
native counters and executable callouts retain independent decisions. Word
selected-return ACCEPT, asserted-only COMMIT and cross-host compiled-EndAnchored
ordinary-dot star/ACCEPT inference remain gated. Broader admission/lowering,
partial matching, iteration, substitution, strict BRE/ERE/GNU facades, public
APIs, controlled-host performance and consumer migrations remain roadmap work.
Grep remains the final migration.

Next: freeze supported/rejected/deferred profiles for raw8, UTF8, raw16 and
UTF16, attach fixtures and deviations, and define public package API exit
criteria before expanding the remaining operations.
