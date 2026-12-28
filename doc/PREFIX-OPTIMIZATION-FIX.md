# Preserve optional-prefix search results

Basic `a\?b` must find `b` at offset zero in both `b` and `bab`.
The literal-prefix analyzer kept `a` as mandatory and skipped that start.
The same error affected permissive Extended expressions such as `a+?b`.

The analyzer now abandons prefix inference at escaped question mark,
escaped plus and bare plus. A later repetition can make those terms optional.
This conservative choice also disables some safe prefix shortcuts. The
matching language, captures and coordinates continue to use the existing parser
and matcher.

## Regression checks

The 32 cases in `tests/Regression/PrefixOptimizationTests.cs` cover ordinary,
asynchronous and prepared searches, empty matches, raw bytes, UTF-8, UTF-16,
captures and nonzero starts. Sixteen cases compare searches across every
position of all 63 strings of up to five characters over `a` and `b`.
This includes optional-prefix failures and interval and ordinary ERE controls.

On the original source, 23 of these 32 cases failed. The corrected source
passes all 246 cases on .NET 8, 9 and 10. The result contract verifies the
214 frozen cases and 32 new cases as separate subsets.

## Extraction evidence

`Icod.Expressions-A05-Source-Blobs.txt` stays byte-identical to the extraction
manifest. `Icod.Expressions-Source-Corrections.json` records the original and
corrected analyzer blob hashes with the reason for the change.
`tools/VerifySourceManifest.ps1` pins the original manifest itself, verifies
all 35 original entries and checks every [moved or split file](SHARED-ENGINE.md)
against its recorded hash.
Missing corrections, unknown or duplicate paths and unrelated source drift fail.

Both the shell source check and the CommandFramework comparison use this
verifier. With the original checkout supplied, the comparison also requires
all 35 historical sources to match the original manifest. It compares the
unchanged 13 test files, all 214 test identities and the 44-case fixture.
New regressions live outside the frozen directory.

The source guard tests exercise valid records, malformed or duplicate records,
altered manifest content, omitted exceptions, source drift and an incorrect
original checkout. CI runs the consumer and extraction compatibility workflow
for PRs that change these source or validation inputs.
