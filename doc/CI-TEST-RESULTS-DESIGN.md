# Concurrent CI tests and frozen result validation

Each [native job](CI-VALIDATION.md) calls `packaging/Invoke-Tests.ps1` once.
The invocation uses `TestTfmsInParallel=true` and writes framework-specific
TRX reports to a fresh directory. All three reports are required by
`packaging/test-results.json` for pull requests, main and release validation.

`packaging/VerifyTestResults.ps1` checks the full results and the frozen
subset in the same pass. Each runtime must pass all 214 frozen cases from
120 methods, plus 32 prefix regression cases from three methods, 80 POSIX
anchor outcomes from two methods, 49 provider cases from six methods,
114 capture outcomes from ten methods, 168 shortest outcomes from eleven
methods, 16 mixed repetition outcomes from four methods,
327 bracket/quoting outcomes from fifteen methods, 273 grammar outcomes
from seven methods, 34 work-limit outcomes from twelve methods and 285
execution-flag outcomes from twelve methods, plus 77 input-decoding outcomes
from fourteen methods. The decoding subset includes 30 allocation-growth checks
for strict BRE/ERE and all three GNU providers, plus nine checks for custom
separators and malformed bytes. Another 92 capture-history
outcomes from six methods qualify allocation growth and preserve baseline
selection and exact state budgets. The case-folding subset adds 279 outcomes
from fourteen methods for paired C-locale observations, independent BRE reference
and alphabet checks, source values, operational controls and fixture validation.
The GNU newline subset adds 184 outcomes from ten methods, including 144
classified observations and six prefix regressions.
The GNU bracket subset adds 236 outcomes from eleven methods, including 192
classified success/error observations and 20 fixture-validator cases.
Missing or duplicate reports, stale results, failures, skipped
tests and changes to frozen identities fail the job.

`tests/Build/TestResults.Tests.ps1` checks the repository targets and uses
synthetic TRX reports and a test double for the .NET CLI to exercise the
verifier, argument handling and failure propagation.
