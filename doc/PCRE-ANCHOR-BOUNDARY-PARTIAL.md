# Anchors, boundaries and match-start reset in partial matching

## Operation and admission

The internal Soft/Hard partial entry points now admit absolute and line anchors,
search-start assertions (`\G`), word/nonword boundaries (`\b` and `\B`) and
match-start reset (`\K`) in raw8, UTF8, raw16 and UTF16. They compose with the
previously qualified atoms, groups, alternatives and repetition. Source and
caller newline, multiline, dollar-end-only, alternate-caret and UCP settings
retain their meanings. Existing compiler and runtime limits remain in force.

The whole owned tree still determines admission. Assertions, references, calls,
conditions, cuts, marks and script runs remain deferred. The earlier optimized
FirstLine, raw bounded greedy ALLANY, quantified-expression and byte-extension
gates remain explicit. EndAnchored remains invalid for partial calls.
[Previous operation](PCRE-ATOMIC-CLUSTER-PARTIAL.md)

No public API or selected internal declaration changes. The 25-type snapshot,
v1 158-source/55-caller manifest and 19,808 frozen native protocols are unchanged.
The byte VM and word frame/continuation executor remain the only executors.

## EOF and reported-start rules

| Pattern / subject | Soft | Hard |
|---|---|---|
| `a$` or `a\z` / `a` | Complete `0:1`. | Partial `0:1`. |
| `a\Z` / `a`-LF | Complete `0:1`. | Partial `0:2`, including the final newline. |
| `(?m:a$)` / `a`-LF | Complete `0:1`. | Complete `0:1`; an internal line ending is established. |
| `(*CRLF)a$` / `a`-CR | Partial `0:2`. | Partial `0:2`; CR may become the final CRLF. |
| `\b` / empty, partial JIT | No match. | No match. |
| `\B` / empty, partial JIT | Complete empty. | Complete empty. |
| `(*NO_JIT)\b` / empty | Partial `0:0`. | Partial `0:0`. |
| `(*NO_JIT)\B` / empty | Complete empty. | Partial `0:0`. |
| `a\K` / `a` | Complete `1:0`. | Complete `1:0`. |
| `a\Kb` / `a` | Partial `0:1`. | Partial `0:1`. |

Absolute/final-end assertions can report a frontier without a failed consuming
atom. A successful final-newline assertion records the physical subject end,
even when the assertion is positioned before that newline. Multiline dollar
checks EOF through the existing empty-frontier rule; an established internal
newline does not itself create a frontier. A final CR under CRLF rules has a
separate frontier even when the current anchor predicate fails. NotEol and
compiled disabled anchors keep their existing suppression rules.

Boundary EOF checks happen after the bounded preceding-character inspection,
before ordinary retries. Partial JIT suppresses a boundary-only frontier on an
empty subject; the interpreter reports it. A boundary or absolute-start escape
also supplies native left-context metadata, which can permit an empty frontier
elsewhere in a non-nullable pattern. For example, `a\b` against empty input
reports `0:0` in the qualified unanchored operation.

Partial ranges always begin at the attempted candidate, independently of `\K`.
Complete results keep their reset group-zero range and every numbered/named
capture in original input coordinates. Soft may retain a frontier and later
complete through another path with different capture participation. Hard stops
at its first frontier. Existing capture journaling restores resets on failed
paths; errors discard any remembered frontier.

## Left context and interpreter start study

Admission records whole-tree left-context and start-assertion facts independently
of optional search optimization. The existing word compiler's validation window
remains authoritative. The byte partial interpreter uses the corresponding
one-scalar reverse-context window when a boundary or absolute-start assertion
is present; its existing strict UTF validation remains unchanged. Grapheme RI
context follows that window as well. No borrowed subject span survives a call.

Pinned C evidence establishes a further start-study boundary. With optimization
enabled, the anchored interpreter can reject a missing first unit before any VM
EOF attempt: `(*NO_JIT)\Aa` against empty input returns no match, whereas
`(*NO_JIT)(*NO_START_OPT)\Aa` reports a partial. This depends on first-unit and
bitmap study, beyond the current partial contract.

One conservative family therefore requires caller/source NoStartOptimize:

- The owned tree contains a word boundary or absolute-start assertion; and
- The call uses Anchored, or source NO_JIT combines with compiled anchoring or
  any retained source start assertion.

The second source condition conservatively includes start assertions anywhere
in the admitted tree. The guard applies before subject-span access and follows
the invalid-mode/compilation/EndAnchored checks. It does not change complete
matching. Compiled anchoring alone retains partial JIT dispatch. Unanchored
NO_JIT boundary paths remain qualified. This joins the existing start-study
work; it is not an approximation of a native bitmap.

A second family covers any possible consumption after an end assertion,
including a later group/repeat iteration. It requires both NoStartOptimize and
interpreter dispatch (source NO_JIT or call-time Anchored). This preserves common
terminal forms such as `a$` while qualifying less usual forms such as `\zX`,
`(*CRLF)(?m:$)a` and `(*CRLF)\b$X`. Reduced native JIT results still differ with start optimization disabled; the
existing interpreter with study disabled supplies the bounded contract. Structural end/consumption
facts follow groups, alternatives, atomic wrappers and repeat counts, without
approximating native first-unit bitmaps. Guards reject the remaining family
before subject access.

## Qualification and delivery

The [new suite](../tests/Pcre/PcreAnchorBoundaryPartialTests.cs) adds 9,953 tests.
Together with the earlier partial suites, focused qualification is 60,243 tests.
It covers source/caller anchor and newline settings, eight compiled policy
combinations and all 64 call masks, original-unit valid starts, UCP boundaries,
reset captures, complete-only controls, exact work budgets, cancellation at every
charged step, frame exhaustion, reuse, poisoned views and concurrent calls.
Remaining admission and invalid-option checks run against unreadable memory.

The independent pinned C oracle adds 928 supplementary protocols without
changing the frozen corpus. The native bridge reproduces their status, defined
ranges and completed capture vectors, including interpreter/JIT EOF behavior,
start-study controls, eliminated boundary context and nonzero regional starts.
Using the build from the [native reproduction instructions](../tests/Pcre/Native/partial-contract.md):

```sh
./partial-oracle < tests/Pcre/Native/anchor-boundary-partial.queries > actual.txt
diff -u tests/Pcre/Native/anchor-boundary-partial.txt actual.txt
```

The [package consumer](../samples/PackageSmoke/PcreAnchorBoundaryPartialSmoke.cs)
adds a required 256-protocol record with four view, eight cancellation and four
reuse controls. All 43 distinct PCRE package records remain required, including
the existing 256 atomic/cluster, 256 atom/repeat, 192 finite-regex, 136 literal
and 347 word protocols. PR validation remains net8.0 on Linux x64; main/release
retain their broader matrix. [CI policy](CI-PR-NET8-LINUX.md)

Next: bounded positive/negative lookahead and lookbehind partial execution,
including their validation windows, capture rollback and EOF propagation.
References, calls, conditions and cuts follow before iteration and substitution.
