# PCRE four-mode admission inventory

This inventory began with [#379](https://github.com/uniblab/Icod.Expressions/pull/379), at merge `cd9ec2a`. The current decisions include [native word UTF/UCP directives](PCRE-WORD-MODE-DIRECTIVES.md), [global casing/empty policies](PCRE-WORD-GLOBAL-POLICIES.md), [NO_JIT dispatch](PCRE-WORD-NO-JIT.md) and [NO_AUTO_POSSESS](PCRE-WORD-NO-AUTO-POSSESS.md). It covers the existing parser's construct families, every current caller-option member, and the retained qualification gates. It does not freeze the public API or claim parity for every combination of admitted constructs. The [supported-profile freeze](PCRE-SUPPORTED-PROFILES.md) records the reviewed internal complete-match baseline and public delivery gates. The [roadmap](PCRE-ROADMAP-STATUS.md) schedules implementation from these decisions.

## Reading the decisions

The columns initialize raw bytes, strict UTF-8, raw 16-bit units, or strict UTF-16. Recognized source directives can select UTF or UCP after that initialization, using width-appropriate aliases. Source mode changes are a separate decision from caller option exposure.

| Entry | Meaning |
|---|---|
| S | The exact representative compiles and its match/no-match, full capture vector and successful label agree with the pinned reference on the exercised subjects. |
| D/U0 | Native-valid source is deferred by the managed profile with UnsupportedSyntax at original offset 0. |
| D/I0 | Native-valid source is deferred with InvalidSyntax at original offset 0. |
| R/U0 or R/I0 | The reference rejects this source in that width/mode; the managed compiler also rejects it with the listed diagnostic. |

U means UnsupportedSyntax, I means InvalidSyntax, and the number is the managed original-unit offset. Native error numbers and end-of-token error positions are not equated to managed opener diagnostics. A deferred row is an implementation or qualification gap, not a newly supported feature. S remains subject to source shape, mode and resource limits.

The executable source of these 158 decisions is [PcreFourModeAdmissionCases.cs](../tests/Pcre/PcreFourModeAdmissionCases.cs). [PcreFourModeAdmissionTests.cs](../tests/Pcre/PcreFourModeAdmissionTests.cs) runs all four columns against PCRE.NET 1.6.0 / PCRE2 10.48. It checks each supplied subject, empty input, and a prefixed subject, with duplicates removed. Byte input uses UTF-8 encoding as original bytes even in raw mode; word input uses original UTF-16 units. Raw profiles therefore need not identify the same characters. Each width is compared to its own native oracle, without converting captured coordinates. Signed reset endpoints use the authoritative native end rather than the wrapper's clamped Length.

The table is a compact admission audit. Broader policy, malformed-input, Unicode, coordinate, resource and package suites remain the feature-specific evidence. Reference compilation of a deferred shape is checked even when managed execution is unavailable. The selected-ACCEPT gate's native interpreter error is covered separately by the existing word ACCEPT suite.

## Snapshot counts

These counts describe the named representatives, not a percentage of PCRE completion.

| Mode | Supported representatives | Native-valid deferrals | Native-invalid rejections |
|---|---:|---:|---:|
| Raw8 | 144 | 5 | 9 |
| UTF8 | 146 | 6 | 6 |
| Raw16 | 138 | 12 | 8 |
| UTF16 | 138 | 14 | 6 |

## Atoms

| Fixture ID | Representative source | Raw8 | UTF8 | Raw16 | UTF16 |
|---|---|---|---|---|---|
| `literal` | `a` | S | S | S | S |
| `dot` | `(.)` | S | S | S | S |

## Anchors

| Fixture ID | Representative source | Raw8 | UTF8 | Raw16 | UTF16 |
|---|---|---|---|---|---|
| `absolute-anchors` | `\A(a)\z` | S | S | S | S |
| `line-anchors` | `(?m)^(a)$` | S | S | S | S |
| `final-newline` | `(a)\Z` | S | S | S | S |
| `search-start` | `\G(a)` | S | S | S | S |
| `reset-start` | `a\K(b)` | S | S | S | S |
| `word-boundary` | `\b(a)\B` | S | S | S | S |

## Escapes

| Fixture ID | Representative source | Raw8 | UTF8 | Raw16 | UTF16 |
|---|---|---|---|---|---|
| `hex-octal-control` | `(\x61\o{142}\cC)` | S | S | S | S |
| `quoted` | `\Q(a+)\E` | S | S | S | S |
| `fixed-space` | `(\h\v)` | S | S | S | S |
| `newline-sequence` | `(\R)` | S | S | S | S |
| `grapheme` | `(\X)` | S | S | S | S |
| `non-newline` | `(\N)` | S | S | S | S |
| `code-unit` | `(\C)` | S | D/U1 | S | D/U1 |
| `unicode-escape` | `\N{U+0061}` | R/I0 | S | R/I0 | S |
| `wide-numeric` | `(\x{100})` | R/I1 | S | S | S |
| `bad-escape` | `\q` | R/U0 | R/U0 | R/U0 | R/U0 |

## Classes

| Fixture ID | Representative source | Raw8 | UTF8 | Raw16 | UTF16 |
|---|---|---|---|---|---|
| `bracket` | `([a-c])` | S | S | S | S |
| `negated-bracket` | `([^a])` | S | S | S | S |
| `shorthand` | `(\d\w\s)` | S | S | S | S |
| `posix` | `([[:alpha:]])` | S | S | S | S |
| `category` | `(\p{L})` | S | S | S | S |
| `script` | `(\p{sc=Latin})` | S | S | S | S |
| `script-extension` | `(\p{scx=Latin})` | S | S | S | S |
| `binary` | `(\p{Alphabetic})` | S | S | S | S |
| `bidi` | `(\p{bc=L})` | S | S | S | S |
| `ucp-shorthand` | `(\w+)`; caller UCP | S | S | S | S |
| `any-property` | `(\p{Any})` | S | S | S | S |
| `xuc-property` | `(\p{Xuc})` | S | S | S | S |
| `perl-algebra` | `((?[[a-z] - [aeiou]]))` | S | S | S | S |
| `uts-algebra` | `([a-z--[aeiou]])`; caller AltExtendedClass | S | S | S | S |

## Groups

| Fixture ID | Representative source | Raw8 | UTF8 | Raw16 | UTF16 |
|---|---|---|---|---|---|
| `alternation` | `(a\|b)` | S | S | S | S |
| `noncapturing` | `(?:a)` | S | S | S | S |
| `named-angle` | `(?<x>a)` | S | S | S | S |
| `named-quote` | `(?'x'a)` | S | S | S | S |
| `named-python` | `(?P<x>a)` | S | S | S | S |
| `branch-reset` | `(?\|(a)\|(b))` | S | S | S | S |
| `comment` | `(?#note)(a)` | S | S | S | S |
| `duplicate-name` | `(?J)(?<x>a)\|(?<x>b)` | S | S | S | S |
| `atomic` | `(?>a\|ab)b` | S | S | S | S |
| `atomic-alias` | `(*atomic:a\|ab)b` | S | S | S | S |

## Repeats

| Fixture ID | Representative source | Raw8 | UTF8 | Raw16 | UTF16 |
|---|---|---|---|---|---|
| `greedy` | `(a+)` | S | S | S | S |
| `lazy` | `(a+?)` | S | S | S | S |
| `possessive` | `(a++)a` | S | S | S | S |
| `counted` | `(a{1,3})` | S | S | S | S |
| `zero-repeat` | `(a){0}b` | S | S | S | S |
| `brace-literal` | `a{z}` | S | S | S | S |

## References

| Fixture ID | Representative source | Raw8 | UTF8 | Raw16 | UTF16 |
|---|---|---|---|---|---|
| `numbered-reference` | `(a)\1` | S | S | S | S |
| `named-reference` | `(?<x>a)\k<x>` | S | S | S | S |
| `relative-reference` | `(a)\g{-1}` | S | S | S | S |

## Calls

| Fixture ID | Representative source | Raw8 | UTF8 | Raw16 | UTF16 |
|---|---|---|---|---|---|
| `named-call` | `(?(DEFINE)(?<x>a))(?&x)` | S | S | S | S |
| `numbered-call` | `(a)(?1)` | S | S | S | S |
| `relative-call` | `(a)(?-1)` | S | S | S | S |
| `recursive-call` | `(?(DEFINE)(?<x>a(?&x)?))(?&x)` | S | S | S | S |
| `selected-returns` | `(?(DEFINE)(?<g>(a)))(?&g(2))\2` | S | S | S | S |

## Assertions

| Fixture ID | Representative source | Raw8 | UTF8 | Raw16 | UTF16 |
|---|---|---|---|---|---|
| `positive-ahead` | `(?=(a))a` | S | S | S | S |
| `negative-ahead` | `(?!(b))a` | S | S | S | S |
| `positive-behind` | `(?<=(a))b` | S | S | S | S |
| `negative-behind` | `(?<!(b))a` | S | S | S | S |
| `variable-behind` | `(?<=a{1,2})b` | S | S | S | S |
| `nonatomic-ahead` | `(?*(a\|ab))\1c` | S | S | S | S |
| `nonatomic-behind` | `(?<*(a))b` | S | S | S | S |
| `alias-pla` | `(*pla:a)a` | S | S | S | S |
| `alias-positive_lookahead` | `(*positive_lookahead:a)a` | S | S | S | S |
| `alias-nla` | `(*nla:b)a` | S | S | S | S |
| `alias-negative_lookahead` | `(*negative_lookahead:b)a` | S | S | S | S |
| `alias-plb` | `(*plb:a)a` | S | S | S | S |
| `alias-positive_lookbehind` | `(*positive_lookbehind:a)a` | S | S | S | S |
| `alias-nlb` | `(*nlb:b)a` | S | S | S | S |
| `alias-negative_lookbehind` | `(*negative_lookbehind:b)a` | S | S | S | S |
| `alias-napla` | `(*napla:a)a` | S | S | S | S |
| `alias-non_atomic_positive_lookahead` | `(*non_atomic_positive_lookahead:a)a` | S | S | S | S |
| `alias-naplb` | `(*naplb:a)a` | S | S | S | S |
| `alias-non_atomic_positive_lookbehind` | `(*non_atomic_positive_lookbehind:a)a` | S | S | S | S |
| `reset-in-assertion` | `(?=a\K)` | R/I0 | R/I0 | R/I0 | R/I0 |
| `allowed-reset-in-assertion` | `(?=a\K)`; caller AllowLookaroundBackslashK | S | S | S | S |

## Conditions

| Fixture ID | Representative source | Raw8 | UTF8 | Raw16 | UTF16 |
|---|---|---|---|---|---|
| `capture-condition` | `(a)?(?(1)b\|c)` | S | S | S | S |
| `assertion-condition` | `(?(?=(a))a\|b)` | S | S | S | S |
| `recursion-condition` | `(?(DEFINE)(?<x>a(?(R)a\|b)))(?&x)` | S | S | S | S |
| `version-condition` | `(?(VERSION>=10.48)a\|b)` | S | S | S | S |
| `definition` | `(?(DEFINE)(?<x>a))(?&x)` | S | S | S | S |

## Scripts

| Fixture ID | Representative source | Raw8 | UTF8 | Raw16 | UTF16 |
|---|---|---|---|---|---|
| `script-sr` | `(*sr:(a+))` | S | S | S | S |
| `script-script_run` | `(*script_run:(a+))` | S | S | S | S |
| `script-asr` | `(*asr:(a+))` | S | S | S | S |
| `script-atomic_script_run` | `(*atomic_script_run:(a+))` | S | S | S | S |

## Verbs

| Fixture ID | Representative source | Raw8 | UTF8 | Raw16 | UTF16 |
|---|---|---|---|---|---|
| `fail` | `(*FAIL)\|a` | S | S | S | S |
| `fail-alias` | `(*F)\|a` | S | S | S | S |
| `accept` | `(a)(*ACCEPT)z` | S | S | S | S |
| `mark` | `(*MARK:M)(a)` | S | S | S | S |
| `mark-alias` | `(*:M)(a)` | S | S | S | S |
| `prune` | `a(*PRUNE)b\|ac` | S | S | S | S |
| `commit` | `a(*COMMIT)b\|ac` | S | S | S | S |
| `then` | `a(*THEN)b\|ac` | S | S | S | S |
| `skip` | `a(*SKIP)b\|a` | S | S | S | S |
| `named-skip` | `a(*MARK:M)(*SKIP:M)b\|a` | S | S | S | S |
| `named-prune` | `a(*PRUNE:M)b\|ac` | S | S | S | S |
| `named-commit` | `a(*COMMIT:M)b\|ac` | S | S | S | S |
| `named-then` | `a(*THEN:M)b\|ac` | S | S | S | S |
| `named-accept` | `(a)(*ACCEPT:M)z` | S | S | S | S |
| `named-fail` | `(*FAIL:M)\|a` | S | S | S | S |

## Inline options

| Fixture ID | Representative source | Raw8 | UTF8 | Raw16 | UTF16 |
|---|---|---|---|---|---|
| `scope-i` | `(?i:(a))` | S | S | S | S |
| `scope-m` | `(?m:^(a)$)` | S | S | S | S |
| `scope-n` | `(?n)(a)(?<x>b)` | S | S | S | S |
| `scope-s` | `(?s:(.))` | S | S | S | S |
| `scope-U` | `(?U:(a+))` | S | S | S | S |
| `scope-J` | `(?J)(?<x>a)\|(?<x>b)` | S | S | S | S |
| `scope-r` | `(?ir:(k))` | S | S | S | S |
| `scope-x` | `(?x) (a) #note` | S | S | S | S |
| `scope-xx` | `(?xx)[ a ]` | S | S | S | S |
| `scope-a` | `(?a)(\w)`; caller UCP | S | S | S | S |
| `scope-aD` | `(?aD)(\d)`; caller UCP | S | S | S | S |
| `scope-aS` | `(?aS)(\s)`; caller UCP | S | S | S | S |
| `scope-aW` | `(?aW)(\w)`; caller UCP | S | S | S | S |
| `scope-aP` | `(?aP)([[:alpha:]])`; caller UCP | S | S | S | S |
| `scope-aT` | `(?aT)([[:xdigit:]])`; caller UCP | S | S | S | S |
| `scope-reset` | `(?is)(?^)(a)` | S | S | S | S |

| `ucp-word-control` | `(\w)`; caller UCP | S | S | S | S |
| `ucp-digit-control` | `(\d)`; caller UCP | S | S | S | S |
| `ucp-space-control` | `(\s)`; caller UCP | S | S | S | S |
| `ucp-alpha-control` | `([[:alpha:]])`; caller UCP | S | S | S | S |
| `ucp-xdigit-control` | `([[:xdigit:]])`; caller UCP | S | S | S | S |
| `ucp-reset-control` | `(?aW)(?^)(\w)`; caller UCP | S | S | S | S |

The ASCII representatives distinguish non-ASCII UCP members from their ASCII followers; exact original-unit captures are frozen in [PcreSupportedProfileTests](../tests/Pcre/PcreSupportedProfileTests.cs). The reset control retains the native ASCII restriction.

## Directives

| Fixture ID | Representative source | Raw8 | UTF8 | Raw16 | UTF16 |
|---|---|---|---|---|---|
| `prefix-LF` | `(*LF)(a)` | S | S | S | S |
| `prefix-CR` | `(*CR)(a)` | S | S | S | S |
| `prefix-NUL` | `(*NUL)(a)` | S | S | S | S |
| `prefix-CRLF` | `(*CRLF)(a)` | S | S | S | S |
| `prefix-ANYCRLF` | `(*ANYCRLF)(a)` | S | S | S | S |
| `prefix-ANY` | `(*ANY)(a)` | S | S | S | S |
| `prefix-BSR_UNICODE` | `(*BSR_UNICODE)(a)` | S | S | S | S |
| `prefix-BSR_ANYCRLF` | `(*BSR_ANYCRLF)(a)` | S | S | S | S |
| `prefix-UTF` | `(*UTF)(a)` | S | S | S | S |
| `prefix-UCP` | `(*UCP)(a)` | S | S | S | S |
| `prefix-CASELESS_RESTRICT` | `(*CASELESS_RESTRICT)(a)` | S | S | S | S |
| `prefix-NO_JIT` | `(*NO_JIT)(a)` | S | S | S | S |
| `prefix-NO_AUTO_POSSESS` | `(*NO_AUTO_POSSESS)(a)` | S | S | S | S |
| `prefix-NO_START_OPT` | `(*NO_START_OPT)(a)` | S | S | S | S |
| `prefix-NO_DOTSTAR_ANCHOR` | `(*NO_DOTSTAR_ANCHOR)(a)` | S | S | S | S |
| `prefix-NOTEMPTY` | `(*NOTEMPTY)(a)` | S | S | S | S |
| `prefix-NOTEMPTY_ATSTART` | `(*NOTEMPTY_ATSTART)(a)` | S | S | S | S |
| `prefix-UTF8` | `(*UTF8)(a)` | S | S | R/U0 | R/U0 |
| `prefix-UTF16` | `(*UTF16)(a)` | R/U0 | R/U0 | S | S |
| `prefix-UTF32` | `(*UTF32)(a)` | R/U0 | R/U0 | R/U0 | R/U0 |
| `prefix-TURKISH_CASING` | `(*TURKISH_CASING)(?i)(i)` | R/I17 | S | R/U0 | D/U0 |
| `limit-MATCH` | `(*LIMIT_MATCH=10000)a` | D/U0 | D/U0 | D/U0 | D/U0 |
| `limit-DEPTH` | `(*LIMIT_DEPTH=10000)a` | D/U0 | D/U0 | D/U0 | D/U0 |
| `limit-HEAP` | `(*LIMIT_HEAP=10000)a` | D/U0 | D/U0 | D/U0 | D/U0 |

## Callouts

| Fixture ID | Representative source | Raw8 | UTF8 | Raw16 | UTF16 |
|---|---|---|---|---|---|
| `callout-number` | `(?C2)a` | D/U0 | D/U0 | D/U0 | D/U0 |
| `callout-string` | `(?C'check')a` | D/U0 | D/U0 | D/U0 | D/U0 |

## Admission bounds

| Fixture ID | Representative source | Raw8 | UTF8 | Raw16 | UTF16 |
|---|---|---|---|---|---|
| `repeat-cap` | `a{65}` | S | S | D/U0 | D/U0 |
| `leaf-cap` | `[65 source members]` | S | S | D/U0 | D/U0 |
| `depth-cap` | `65 nested (?:...) groups` | S | S | D/U0 | D/U0 |
| `erased-cap` | `(?:a{65}){0}a` | S | S | D/U0 | D/U0 |
| `uncalled-cap` | `(?(DEFINE)(?<x>a{65}))a` | S | S | D/U0 | D/U0 |

## Qualification gates

| Fixture ID | Representative source | Raw8 | UTF8 | Raw16 | UTF16 |
|---|---|---|---|---|---|
| `selected-accept-gate` | `\A(?(DEFINE)(?<x>(a)(*ACCEPT:N)b))(?&x(2))\2` | S | S | D/U0 | D/U0 |
| `asserted-commit-gate` | `(*COMMIT:N)(?=a).` | S | S | D/U0 | D/U0 |

## Invalid syntax

| Fixture ID | Representative source | Raw8 | UTF8 | Raw16 | UTF16 |
|---|---|---|---|---|---|
| `malformed-group` | `a(` | R/I1 | R/I1 | R/I1 | R/I1 |
| `misplaced-directive` | `a(*LF)` | R/U1 | R/U1 | R/U1 | R/U1 |

## Caller option exposure

The following 55 rows reconcile every settable member of PcreByteOptions, including its internal work observer. A named word member is an exposed binding, not a promise that all native option combinations are qualified. A dash is an unexposed word caller option. Both word modes have the same option surface. The six Policy members are also checked independently against PcreMatchPolicy. Reflection guards make an added, removed or renamed option fail until this inventory is updated.

[Option decisions](../tests/Pcre/PcreFourModeOptionCases.cs) identify the existing byte qualification suite. Word behavior is additionally covered by the word casing, UCP, ASCII, match-policy, literal, reset, algebra and resource suites. Their bounded contracts remain authoritative.

| Byte member (raw8/UTF8) | Word binding (raw16/UTF16) | Existing byte evidence | Constraint or next work |
|---|---|---|---|
| `MatchWorkLimit` | `MatchWorkLimit` | [PcreResourceContractTests](../tests/Pcre/PcreResourceContractTests.cs) | Managed work units, independent of native match/depth/heap counters. |
| `MaxVarLookbehind` | `-` | [PcreVariableLookbehindLimitReferenceTests](../tests/Pcre/PcreVariableLookbehindLimitReferenceTests.cs) | Word profile uses the fixed 255-character variable-behind ceiling. |
| `MaxPatternLength` | `MaxPatternLength` | [PcrePatternLengthLimitReferenceTests](../tests/Pcre/PcrePatternLengthLimitReferenceTests.cs) | Word source also retains its independent hard cap of 4096 units. |
| `Anchored` | `Policy.Anchored` | [PcreMatchPolicyTests](../tests/Pcre/PcreMatchPolicyTests.cs) | Word defaults use Policy; both widths also accept per-call policy. |
| `EndAnchored` | `Policy.EndAnchored` | [PcreMatchPolicyTests](../tests/Pcre/PcreMatchPolicyTests.cs) | Word defaults use Policy; both widths also accept per-call policy. |
| `NotEmpty` | `Policy.NotEmpty` | [PcreCallerEmptyMatchReferenceTests](../tests/Pcre/PcreCallerEmptyMatchReferenceTests.cs) | Word defaults use Policy; both widths also accept per-call policy. |
| `NotEmptyAtStart` | `Policy.NotEmptyAtStart` | [PcreCallerEmptyMatchReferenceTests](../tests/Pcre/PcreCallerEmptyMatchReferenceTests.cs) | Word defaults use Policy; both widths also accept per-call policy. |
| `NotBol` | `Policy.NotBol` | [PcreCallerLineBoundaryReferenceTests](../tests/Pcre/PcreCallerLineBoundaryReferenceTests.cs) | Word defaults use Policy; both widths also accept per-call policy. |
| `NotEol` | `Policy.NotEol` | [PcreCallerLineBoundaryReferenceTests](../tests/Pcre/PcreCallerLineBoundaryReferenceTests.cs) | Word defaults use Policy; both widths also accept per-call policy. |
| `FirstLine` | `FirstLine` | [PcreWordCallerFirstLineTests](../tests/Pcre/PcreWordCallerFirstLineTests.cs) | Candidate limit relative to the search offset; matches may cross newlines. Literal entry accepts FirstLine; JIT/interpreter SKIP windows are qualified. |
| `Literal` | `@CompileLiteral` | [PcreWordLiteralOptionTests](../tests/Pcre/PcreWordLiteralOptionTests.cs) | Thirty-one exposed caller conflicts are qualified against native LITERAL. Casing, UTF16, FirstLine, NoStartOptimize and newline/BSR settings retain their qualified acceptance; caller restricted casing also has direct native qualification. |
| `NoAutoPossess` | `NoAutoPossess` | [PcreWordCallerOptimizationTests](../tests/Pcre/PcreWordCallerOptimizationTests.cs) | Direct flags share the qualified source controls; literal entry rejects this flag at InvalidSyntax 0. |
| `NoStartOptimize` | `NoStartOptimize` | [PcreWordCallerOptimizationTests](../tests/Pcre/PcreWordCallerOptimizationTests.cs) | Direct flags share the qualified source controls; literal entry accepts this flag. |
| `NoDotStarAnchor` | `NoDotStarAnchor` | [PcreWordCallerOptimizationTests](../tests/Pcre/PcreWordCallerOptimizationTests.cs) | Direct flags share the qualified source controls; literal entry rejects this flag at InvalidSyntax 0. |
| `Caseless` | `Caseless` | [PcreWordCallerCasePolicyTests](../tests/Pcre/PcreWordCallerCasePolicyTests.cs) | Direct native caller flags qualify lexical scopes, classes, references, calls, policies and accepted literal casing. |
| `CaselessRestricted` | `CaselessRestricted` | [PcreWordCallerCasePolicyTests](../tests/Pcre/PcreWordCallerCasePolicyTests.cs) | Direct native extra context restricts ASCII/non-ASCII folds without enabling casing; source resets and literal acceptance are qualified. |
| `TurkishCasing` | `-` | [PcreTurkishCasingReferenceTests](../tests/Pcre/PcreTurkishCasingReferenceTests.cs) | Byte support requires effective UTF and excludes global restricted casing. |
| `DotAll` | `DotAll` | [PcreWordCallerDotAllMultilineTests](../tests/Pcre/PcreWordCallerDotAllMultilineTests.cs) | Original-unit caller initialization and source overrides; literal entry rejects this flag with InvalidSyntax at 0. |
| `Multiline` | `Multiline` | [PcreWordCallerDotAllMultilineTests](../tests/Pcre/PcreWordCallerDotAllMultilineTests.cs) | Original-unit caller initialization and source overrides; literal entry rejects this flag with InvalidSyntax at 0. |
| `DollarEndOnly` | `DollarEndOnly` | [PcreWordCallerAnchorOptionTests](../tests/Pcre/PcreWordCallerAnchorOptionTests.cs) | Direct flags qualify final-newline anchors, multiline/source scopes and policies; literal entry rejects this flag with InvalidSyntax at 0. |
| `AltCircumflex` | `AltCircumflex` | [PcreWordCallerAnchorOptionTests](../tests/Pcre/PcreWordCallerAnchorOptionTests.cs) | Direct flags qualify final-newline anchors, multiline/source scopes and policies; literal entry rejects this flag with InvalidSyntax at 0. |
| `NoAutoCapture` | `NoAutoCapture` | [PcreWordCallerCaptureGreedTests](../tests/Pcre/PcreWordCallerCaptureGreedTests.cs) | Direct caller flags qualify capture metadata, repeat priority and source overrides; literal entry rejects this flag with InvalidSyntax at 0. |
| `Ungreedy` | `Ungreedy` | [PcreWordCallerCaptureGreedTests](../tests/Pcre/PcreWordCallerCaptureGreedTests.cs) | Direct caller flags qualify capture metadata, repeat priority and source overrides; literal entry rejects this flag with InvalidSyntax at 0. |
| `DuplicateNames` | `DuplicateNames` | [PcreWordCallerDuplicateUnsetTests](../tests/Pcre/PcreWordCallerDuplicateUnsetTests.cs) | Direct caller flags qualify names, participation and reference retries; literal entry rejects this flag with InvalidSyntax at 0. |
| `MatchUnsetBackreference` | `MatchUnsetBackreference` | [PcreWordCallerDuplicateUnsetTests](../tests/Pcre/PcreWordCallerDuplicateUnsetTests.cs) | Direct caller flags qualify names, participation and reference retries; literal entry rejects this flag with InvalidSyntax at 0. |
| `Extended` | `Extended` | [PcreWordCallerExtendedTests](../tests/Pcre/PcreWordCallerExtendedTests.cs) | Direct caller flags qualify lexical trivia, source scopes and original-unit offsets; literal entry rejects this flag with InvalidSyntax at 0. |
| `ExtendedMore` | `ExtendedMore` | [PcreWordCallerExtendedTests](../tests/Pcre/PcreWordCallerExtendedTests.cs) | Direct caller flags qualify lexical trivia, source scopes and original-unit offsets; literal entry rejects this flag with InvalidSyntax at 0. |
| `MatchWord` | `-` | [PcreWordLineModeReferenceTests](../tests/Pcre/PcreWordLineModeReferenceTests.cs) | Implicit word/line wrappers are not word-engine caller options. |
| `MatchLine` | `-` | [PcreWordLineModeReferenceTests](../tests/Pcre/PcreWordLineModeReferenceTests.cs) | Implicit word/line wrappers are not word-engine caller options. |
| `Utf8` | `Utf16` | [PcreUtfStartDirectiveReferenceTests](../tests/Pcre/PcreUtfStartDirectiveReferenceTests.cs) | Width-native mode selector; not a subject conversion. |
| `MatchInvalidUtf` | `-` | [PcreInvalidUtfCaptureReferenceTests](../tests/Pcre/PcreInvalidUtfCaptureReferenceTests.cs) | Tolerant UTF16 needs its own validation-window and recovery contract. |
| `NeverUtf` | `NeverUtf` | [PcreWordCallerLockoutTests](../tests/Pcre/PcreWordCallerLockoutTests.cs) | Effective UTF lockout precedes whole-source validation; literal entry rejects this flag at InvalidSyntax 0. |
| `NeverUcp` | `NeverUcp` | [PcreWordCallerLockoutTests](../tests/Pcre/PcreWordCallerLockoutTests.cs) | Effective UCP lockout follows strict source validation; literal entry rejects this flag at InvalidSyntax 0. |
| `NeverBackslashC` | `NeverBackslashC` | [PcreWordCallerLockoutTests](../tests/Pcre/PcreWordCallerLockoutTests.cs) | Lexical code-unit escape lockout preserves native recovery, quoting and name/class boundaries; literal entry rejects this flag at InvalidSyntax 0. |
| `Ucp` | `Ucp` | [PcreWordLiteralOptionTests](../tests/Pcre/PcreWordLiteralOptionTests.cs) | Existing regex semantics remain qualified; literal entry rejects this flag with InvalidSyntax at original offset 0, matching native error 192. |
| `NeverCallout` | `-` | [PcreNeverCalloutReferenceTests](../tests/Pcre/PcreNeverCalloutReferenceTests.cs) | Retain existing byte semantics; qualify missing word caller exposure separately. |
| `AllowLookaroundBackslashK` | `AllowLookaroundBackslashK` | [PcreWordLiteralOptionTests](../tests/Pcre/PcreWordLiteralOptionTests.cs) | Existing regex semantics remain qualified; literal entry rejects this flag with InvalidSyntax at original offset 0, matching native error 192. |
| `AltExtendedClass` | `AltExtendedClass` | [PcreWordLiteralOptionTests](../tests/Pcre/PcreWordLiteralOptionTests.cs) | Existing regex semantics remain qualified; literal entry rejects this flag with InvalidSyntax at original offset 0, matching native error 192. |
| `AltBsux` | `AltBsux` | [PcreWordCallerEscapeTests](../tests/Pcre/PcreWordCallerEscapeTests.cs) | Width-aware alternate escapes preserve incomplete-token/brace ownership; literal entry rejects this flag at InvalidSyntax 0. |
| `ExtraAltBsux` | `ExtraAltBsux` | [PcreWordCallerEscapeTests](../tests/Pcre/PcreWordCallerEscapeTests.cs) | Width-aware alternate escapes preserve incomplete-token/brace ownership; literal entry rejects this flag at InvalidSyntax 0. |
| `AltVerbNames` | `AltVerbNames` | [PcreWordCallerVerbNameTests](../tests/Pcre/PcreWordCallerVerbNameTests.cs) | Word-native decoded names preserve quoting/trivia, NUL identity and named SKIP replay; literal entry rejects this flag at InvalidSyntax 0. |
| `AllowSurrogateEscapes` | `-` | [PcreSurrogateEscapeReferenceTests](../tests/Pcre/PcreSurrogateEscapeReferenceTests.cs) | Escaped surrogate policy is independent of malformed UTF subject recovery. |
| `BadEscapeIsLiteral` | `BadEscapeIsLiteral` | [PcreWordCallerMalformedInputTests](../tests/Pcre/PcreWordCallerMalformedInputTests.cs) | Transactional recovery preserves native eligibility, reference bounds and literal-only verb names; literal entry rejects this flag at InvalidSyntax 0. |
| `AsciiBsD` | `AsciiBsD` | [PcreWordLiteralOptionTests](../tests/Pcre/PcreWordLiteralOptionTests.cs) | Existing regex semantics remain qualified; literal entry rejects this flag with InvalidSyntax at original offset 0, matching native error 192. |
| `AsciiBsS` | `AsciiBsS` | [PcreWordLiteralOptionTests](../tests/Pcre/PcreWordLiteralOptionTests.cs) | Existing regex semantics remain qualified; literal entry rejects this flag with InvalidSyntax at original offset 0, matching native error 192. |
| `AsciiBsW` | `AsciiBsW` | [PcreWordLiteralOptionTests](../tests/Pcre/PcreWordLiteralOptionTests.cs) | Existing regex semantics remain qualified; literal entry rejects this flag with InvalidSyntax at original offset 0, matching native error 192. |
| `AsciiPosix` | `AsciiPosix` | [PcreWordLiteralOptionTests](../tests/Pcre/PcreWordLiteralOptionTests.cs) | Existing regex semantics remain qualified; literal entry rejects this flag with InvalidSyntax at original offset 0, matching native error 192. |
| `AsciiDigit` | `AsciiDigit` | [PcreWordLiteralOptionTests](../tests/Pcre/PcreWordLiteralOptionTests.cs) | Existing regex semantics remain qualified; literal entry rejects this flag with InvalidSyntax at original offset 0, matching native error 192. |
| `PythonOctal` | `PythonOctal` | [PcreWordCallerNumericEscapeTests](../tests/Pcre/PcreWordCallerNumericEscapeTests.cs) | Three octal digits override references and retain the native byte ceiling in word modes; literal entry rejects this flag at InvalidSyntax 0. |
| `NoBackslashZero` | `NoBackslashZero` | [PcreWordCallerNumericEscapeTests](../tests/Pcre/PcreWordCallerNumericEscapeTests.cs) | Bare zero rejection preserves multi-digit/braced forms, recovery and original numeric offsets; literal entry rejects this flag at InvalidSyntax 0. |
| `EscapedCrIsLf` | `EscapedCrIsLf` | [PcreWordCallerEscapedCrTests](../tests/Pcre/PcreWordCallerEscapedCrTests.cs) | Only the r escape remaps to LF; quoting, actual/control/numeric CR and source newline conventions retain their meanings; literal entry rejects this flag at InvalidSyntax 0. |
| `AllowEmptyClass` | `AllowEmptyClass` | [PcreWordCallerMalformedInputTests](../tests/Pcre/PcreWordCallerMalformedInputTests.cs) | Empty/ALLANY word atoms retain original-unit membership, UTS boundaries and empty-source lookbehind errors; literal entry rejects this flag at InvalidSyntax 0. |
| `AnyCrLfNewline` | `AnyCrLfNewline` | [PcreWordCallerContextTests](../tests/Pcre/PcreWordCallerContextTests.cs) | Caller LF/ANYCRLF context preserves source overrides, FirstLine and explicit CR/LF literal entry in original units. |
| `BsrAnyCrLf` | `BsrAnyCrLf` | [PcreWordCallerContextTests](../tests/Pcre/PcreWordCallerContextTests.cs) | Caller Unicode/ANYCRLF backslash-R context is independent of newline selection; source overrides and literal entry retain native behavior. |
| `WorkObserver` | `WorkObserver` | [PcreResourceContractTests](../tests/Pcre/PcreResourceContractTests.cs) | Internal deterministic cancellation hook, not a PCRE2 option. |

## Admission limits and independent deferrals

| Gate | Current decision and evidence |
|---|---|
| Word source and expansion | At most 4,096 source units, 64 source group levels, 64 branches/choice products, 64 finite copies, 64 unbounded repeats and 4,096 expanded nodes. These are bounded-profile limits, not general PCRE2 syntax errors. [Compiler](../src/Pcre/PcreWordSequenceCompiler.cs) and the admission-bound rows pin representative exclusions, including uncalled definitions. |
| Word classes | Ordinary leaves retain the 64-member admission rule and their existing stored-member limit. Extended classes cap source members at 64 per leaf and aggregate folded members and terms independently at 4,096. Erased and uncalled bodies are validated. [Algebra evidence](PCRE-WORD-CLASS-ALGEBRA.md) |
| Shared parser/resources | Parser depth/capture limits remain separate from word lowering. Both execution paths bound frames, journals, work and cancellation; word retries/calls/history share 1,024 frames. Native LIMIT_MATCH/DEPTH/HEAP directives remain deferred; managed work units must not be relabeled as native counters. [Resource contract](PCRE-RESOURCE-ERROR-CONTRACT.md) |
| Ordinary Any/Xuc on words | Supported through the shared property gate for direct, class and extended-class forms. Exhaustive native raw16 membership and strict/caller/resource/package cases qualify the profiles. Xuc excludes raw surrogate units; Any matches each raw unit. [Property evidence](PCRE-WORD-ANY-XUC.md) |
| Code-unit escapes | Raw8 and raw16 execution are admitted through the arbitrary-unit atom. Raw16 consumes one original unit, including an isolated surrogate or half a pair. UTF execution remains deferred and requires split-scalar capture, restart, validation and JIT/interpreter decisions. [Word evidence](PCRE-WORD-CODE-UNIT.md) · [Byte evidence](PCRE-BYTE-CODE-UNIT-DESIGN.md) |
| ACCEPT with selected returns | Explicitly deferred on words, including erased definitions. The pinned word interpreter can return INTERNAL (-44) where JIT succeeds. Preserve the exclusion until dispatch and capture-return behavior have a contract. [Word ACCEPT](PCRE-WORD-ACCEPT.md) |
| Compiled-EndAnchored ordinary-dot star/ACCEPT | Deferred when default JIT line-start inference would apply: Windows native JIT differs from the other pinned hosts (x64 CRLF; ARM64 additional newline conventions). NO_DOTSTAR_ANCHOR, NO_START_OPT and NO_JIT provide stable qualified forms. [Star-policy evidence](PCRE-WORD-NO-DOTSTAR-ANCHOR.md) |
| Asserted-only COMMIT entry | Explicitly deferred when the first-unit proof comes only from a positive assertion. Required-unit and start-bitmap interactions need separate qualification. [Word cuts](PCRE-WORD-CUTS.md) |
| Tolerant UTF16 and NO_UTF_CHECK | Neither is exposed. Specify original-unit recovery, validation windows, malformed starts/captures and reuse before adding either policy. Strict whole-source and subject-window behavior remains covered by the word suites. [Malformed width tests](../tests/Pcre/PcreDualWidthMalformedSubjectTests.cs) |
| Executable and automatic callouts | Deferred. Manual callout tokens are rejected in all four modes. Native acceptance without a callback is not callback support; callback data, continuation, cancellation and exception behavior still need design. |
| Partial, iteration, substitution | No public PCRE delivery claim. Soft/hard partial results, empty-match retry, replacement language and bounded native-width output remain P13 work. |
| Byte optimizer and malformed fragments | Existing #102 start-search differences and #100's bounded valid-fragment contract remain separate gates. This audit does not close them. [Byte contract](PCRE-INTERNAL-CONTRACT.md) |

## Implementation sequence from this audit

**Completed: word global mode resolution before validation.** Native UTF/UTF16 and UCP prefixes now select the effective word mode using the owned original source. Width-inappropriate aliases remain rejected; validation, literal-entry independence, original offsets and caller/source behavior have native fixtures. [Implementation evidence](PCRE-WORD-MODE-DIRECTIVES.md)

**Completed: global casing and empty-match policies.** CASELESS_RESTRICT initializes lexical casing and NOTEMPTY/ATSTART accumulate with caller defaults. Native policy comparisons, source/subject ownership, resources and package cases qualify these admissions. [Implementation evidence](PCRE-WORD-GLOBAL-POLICIES.md)

**Completed: source NO_JIT dispatch.** The owned prefix selects interpreter semantics for validation windows, captures, marks, grapheme retries and named-SKIP replay. Native JIT/interpreter witnesses and package cases distinguish dispatch from prefix admission. [Implementation evidence](PCRE-WORD-NO-JIT.md)

**Completed: source NO_AUTO_POSSESS and bounded terminal commits.** Word compilation commits greedy terminal scalar repeats at the source end through ordinary trailing groups when no call targets are present. The source directive retains finite and terminal runtime retries. Original admission costs and explicit possession remain qualified. [Implementation evidence](PCRE-WORD-NO-AUTO-POSSESS.md)

**Completed: source NO_START_OPT.** Word compilation disables qualified COMMIT candidate study, PRUNE literal scan caching and CRLF start-class/fixed-prefix proofs. Explicit newline entry, NO_JIT dispatch, automatic possession and independent admission gates remain qualified. [Implementation evidence](PCRE-WORD-NO-START-OPT.md)

**Completed: source NO_DOTSTAR_ANCHOR and bounded star inference.** Shared source analysis qualifies default DotAll/ALLANY anchoring through mandatory groups and alternatives, reference/cut exclusions and ordinary-dot JIT line-start search. The directive restores candidate retries; explicit anchors and other policies stay independent. [Implementation evidence](PCRE-WORD-NO-DOTSTAR-ANCHOR.md)

**Completed: ordinary word Any/Xuc properties.** Direct/class forms share pinned scalar membership with extended classes; Xuc raw-surrogate exclusion has exhaustive native16 evidence. [Implementation evidence](PCRE-WORD-ANY-XUC.md)

**Completed: raw16 code-unit execution.** Raw16 `\C` uses the shared arbitrary-unit atom with exhaustive native membership, original-unit captures and package evidence. UTF code-unit execution remains deferred. [Implementation evidence](PCRE-WORD-CODE-UNIT.md)

**Completed: caller DotAll and Multiline.** Caller flags initialize the existing word grammar directly; source overrides, native-width controls and literal conflicts retain their qualified contracts. [Implementation evidence](PCRE-WORD-CALLER-DOTALL-MULTILINE.md)

**Completed: caller NoAutoCapture and Ungreedy.** Direct flags qualify anonymous suppression, named capture numbering, source scopes, repeat priority, literal conflicts and bounded lazy-literal JIT candidate retries. [Implementation evidence](PCRE-WORD-CALLER-CAPTURE-GREED.md)

**Completed: caller Extended and ExtendedMore.** Both flags initialize the shared lexical parser directly. Native caller bits qualify Unicode whitespace, comments, class spacing, source resets, validation, policies and literal conflicts. [Implementation evidence](PCRE-WORD-CALLER-EXTENDED.md)

**Completed: caller DuplicateNames and MatchUnsetBackreference.** Direct flags qualify duplicate-name metadata/lookup, participating and unset references, source J scopes, calls/conditions, validation, resources and literal conflicts. Canonical names retain UTF-16 ordinal order; native lookup order remains distinct. [Implementation evidence](PCRE-WORD-CALLER-DUPLICATE-UNSET.md)

**Completed: caller DollarEndOnly and AltCircumflex.** Direct flags qualify final-newline anchors, multiline/reset scopes, policies and literal conflicts. Bounded interpreter start-line analysis preserves CRLF candidate search, direct starts and NO_START_OPT controls. [Implementation evidence](PCRE-WORD-CALLER-ANCHORS.md)

**Completed: caller FirstLine.** Native flags qualify original-unit candidate windows, spanning matches, accepted literal entry/casing, source/dispatch and SKIP restarts, policies, validation and resources. [Implementation evidence](PCRE-WORD-CALLER-FIRSTLINE.md)

**Completed: caller optimization controls.** All three flags share existing source controls; native flag combinations qualify candidate studies, capture/cut/FirstLine/SKIP behavior, literal acceptance/conflicts, policies and resources. [Implementation evidence](PCRE-WORD-CALLER-OPTIMIZATION.md)

**Completed: caller alternate escapes.** AltBsux and ExtraAltBsux qualify width-aware units/scalars, token fallback, brace ownership, classes, captures/cuts, policies, original diagnostics, literal conflicts and resources. [Implementation evidence](PCRE-WORD-CALLER-ESCAPES.md)

**Completed: caller alternate verb names.** AltVerbNames qualifies word-native decoded labels, quoting/trivia, exact/NUL identity, empty decoded arguments, all verbs and SKIP history, original diagnostics, literal conflicts and resources. [Implementation evidence](PCRE-WORD-CALLER-VERB-NAMES.md)

**Completed: caller malformed-syntax policies.** Direct native flags/context qualify BadEscapeIsLiteral and AllowEmptyClass, transactional recovery and retained errors, empty/ALLANY word atoms, UTS/Perl boundaries, original diagnostics, literal conflicts and resources. [Implementation evidence](PCRE-WORD-CALLER-MALFORMED-INPUT.md)

**Completed: caller compile lockouts.** NeverUtf, NeverUcp and NeverBackslashC qualify effective-mode guards and validation priority, lexical recovery/quoting/class boundaries, original diagnostics, literal conflicts and resources. [Implementation evidence](PCRE-WORD-CALLER-LOCKOUTS.md)

**Completed: caller numeric-escape policies.** PythonOctal and NoBackslashZero qualify native numeric/reference selection, word/Python bounds, bare-zero and recovery rules, class/name boundaries, original diagnostics, literal conflicts and resources. [Implementation evidence](PCRE-WORD-CALLER-NUMERIC-ESCAPES.md)

**Completed: caller escaped-CR policy.** EscapedCrIsLf qualifies r-escape remapping, unchanged CR forms, class/range and name identity, source newline composition, original diagnostics, literal conflicts and deterministic resources. [Implementation evidence](PCRE-WORD-CALLER-ESCAPED-CR.md)

**Completed: caller newline/BSR contexts.** AnyCrLfNewline and BsrAnyCrLf initialize shared native-width settings. Source precedence, lexical comments, atoms/anchors, FirstLine and CRLF-tail literal entry preserve original units, validation and resources. [Implementation evidence](PCRE-WORD-CALLER-CONTEXTS.md)

**Completed: exposed literal-option conflicts.** Ucp, AltExtendedClass, AllowLookaroundBackslashK and the five ASCII controls reject literal entry with native error priority; all 256 combinations, earlier conflicts, accepted literal settings and regex behavior have native qualification. Thirty-one exposed conflicts are now covered. [Implementation evidence](PCRE-WORD-LITERAL-OPTIONS.md)

**Completed: caller restricted casing and bounded caller/source audit.** Direct native extra context qualifies raw/UTF casing, source/reset scopes, literal acceptance, classes, references, calls, cuts, original diagnostics and resources. The 55-row caller inventory retains explicit width-specific deferrals. [Implementation evidence](PCRE-WORD-CALLER-CASING.md)

**Completed: internal supported-profile freeze.** The v1 manifest pins 158 source and 55 caller decisions; the compiled API gate now covers 21 byte, word and shared types. Strong ASCII representatives and original-unit outcomes preserve native scope/reset behavior. [Profiles and public delivery gates](PCRE-SUPPORTED-PROFILES.md)

**Completed: native partial contracts.** The [independent native corpus](PCRE-NATIVE-PARTIAL-CONTRACT.md) qualifies soft/hard result data, dispatch, policies and error/resource behavior. Managed entry points retain the v1 complete-only profile.

**Completed: literal partial execution.** A reviewed [internal extension](PCRE-LITERAL-PARTIAL.md) uses both existing executors and preserves the v1 complete-only entry points. It adds distinct partial results, explicit operation guards and a separate 136-protocol package gate.

**Completed: finite-regex partial propagation.** The [reviewed operation](PCRE-REGEX-PARTIAL.md) covers literal sequences, capturing/noncapturing groups and ordered alternatives, nullable EOF frontiers and an explicit optimized-FirstLine policy gate, with a separate 192-protocol package gate.

**Completed: ordinary atom/repeat partial propagation.** The [reviewed operation](PCRE-ATOM-REPEAT-PARTIAL.md) covers dot/classes/properties and ordinary greedy/lazy atom/group repeats, with a 256-protocol package gate. Raw bounded greedy ALLANY and quantified-expression decisions remain explicit.

1. **Implement bounded atomic/possessive and newline/grapheme partial execution.** Qualify irreversible choices, CRLF ambiguity and extendible clusters before assertions/calls/conditions/anchors/reset/cuts.
2. **Reconcile admission and deferred execution.** Address selected-return ACCEPT, asserted COMMIT, resource counters, broader lowering and UTF code-unit behavior with reduced native fixtures. Tolerant UTF16, NO_UTF_CHECK and callback execution remain independent decisions.
3. **Qualify public delivery.** Expand cross-width/native fixtures and controlled-host measurements; finish partial/iteration/substitution; freeze the public API and ordinary package consumers. Grep remains the last migration.

The next PR qualifies atomic/possessive and newline/grapheme partial execution. The required word package gate is now 347 protocols.
