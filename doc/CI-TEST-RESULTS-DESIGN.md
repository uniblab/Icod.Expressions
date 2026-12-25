# Concurrent CI tests and frozen result validation

Approved direction: keep six native OS/architecture jobs and net8/9/10 coverage; remove duplicate frozen execution and run target frameworks concurrently. Local Debug, PR Staging, main/tag Release and single-library packaging stay configured.

Shared packaging scripts run one SDK multi-target test invocation with explicit TestTfmsInParallel=true and framework-specific TRX names. A repository contract enables strict verification in a fresh unique directory. Expressions verifies all 214 frozen cases from 120 method identities. The
PR and main jobs select .NET 8 and .NET 10 respectively.

Use synthetic TRX and a fake dotnet command to test failure propagation, freshness, identities, counts, and concurrency arguments on Windows/Linux/macOS. Run Expressions real six-platform CI and compare elapsed times with PR158 run512. Both repositories receive identical shared scripts. User merges both PRs; no publication.
