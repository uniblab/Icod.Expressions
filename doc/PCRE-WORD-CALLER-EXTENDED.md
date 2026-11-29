# Word caller Extended and ExtendedMore

## Contract

The internal word options expose Extended and ExtendedMore for raw16 and
strict UTF16 regex compilation. They initialize the existing shared lexical
parser directly. Extended ignores Pattern_White_Space outside classes and
enables hash comments. ExtendedMore also ignores unquoted spaces and tabs
inside ordinary classes. It enables extended parsing even when Extended is
false; native metadata retains the two caller option bits independently.

Source x/xx scopes, global settings and resets retain native semantics.
Setting x in an xx scope downgrades class spacing rules, while disabling x or
using `(?^)` clears both lexical modes. Quoted and escaped text remains literal.
Perl class algebra and opt-in UTS classes retain their separate grammar rules.
Comment termination follows LF, CR, NUL, CRLF, ANYCRLF or ANY as selected by the
source prefix. Raw surrogate units and supplementary UTF16 scalars keep their
original widths and coordinates.

Literal compilation rejects either flag, including combinations with the four
previously qualified caller flags, with InvalidSyntax at original offset 0.
Native16 reports compile error 192 at 0. The conflict precedes source length
and malformed UTF checks; pre-cancellation and invalid managed work limits keep
their priority. Other literal-option decisions remain separately qualified.

Whole-source UTF validation runs before lexical trivia is ignored. Malformed
units inside comments, quotes, classes, erased repeats, definitions and ACCEPT
tails remain errors. Source text is owned and read at its original coordinates;
whitespace and comments are not removed or transcoded. Unterminated-class
fixtures pin the managed opening position and native end position separately.

## Qualification

`PcreWordCallerExtendedTests` adds **2,058 focused cases**. Native caller bits
0x80 and 0x01000000 pass directly through the test-only width-16 ABI. Caller
flags are not emulated by prefix substitution. Controls check the reported
bits, name tables and agreement between the all-start policy batch and the
existing per-start protocol, including opt-in extended classes. Appended
optional helper parameters preserve all earlier positional calls.

Fixtures compare raw/UTF and UCP profiles, Pattern_White_Space and nearby
nonmembers, both isolated surrogate halves, supplementary scalars, every
selected comment terminator under all six newline conventions, all four new
flag combinations, eight compiled defaults and all 64 match masks at every
valid original start. Raw isolated units use hexadecimal fixture parameters
to preserve unique test identities.

The corpus covers global/scoped settings, downgrade/reset, quotes and escapes,
counted/lazy repeats, ordinary/Perl/UTS classes, source UTF16, references, calls,
assertions/behind, cuts, ACCEPT, marks and signed reset ranges. NO_JIT,
NO_START_OPT and NO_DOTSTAR_ANCHOR controls retain independent behavior. All
64 combinations of the six qualified caller flags run under raw/UTF and
default/interpreter dispatch. Earlier lazy-literal PRUNE/ACCEPT behavior is
also checked with ignored source trivia.

Exact/exhausted work, complete traces, cancellation at every charged step and
subsequent reuse include comments, class spacing, quotes, signed captures and
the bounded lazy-literal candidate retry. Caller and inline forms require
equal work traces; source start directives remain before the inline controls.
Ownership, concurrent reuse, observed subject views, saved names/marks/captures,
strict validation windows and split-scalar starts retain their contracts. An
independent byte/word coordinate map checks valid UTF captures and signed
ranges. Source limits count ignored text as well as retained syntax.

The initial seven tests produced six expected failures before binding the
caller flags and literal conflicts; the source override control already
passed. Expanded controls corrected two fixture assumptions: native reported
bits stay independent, and start directives cannot follow inline flags.
The shared parser, lowering, matcher, native test ABI implementation, public
PCRE surface and structural/resource limits require no changes.

Selected-return ACCEPT, asserted-only COMMIT, compiled-EndAnchored ordinary-dot
star/ACCEPT host differences, native resource counters, Turkish casing and UTF
code-unit execution retain their independent gates. This increment does not
close byte start-search or general cross-width release qualification.

## Package and next increment

Eight package cases bring the required word gate to **165 protocols: 142 native
match/no-match results and 23 diagnostics**, plus two view, six cancellation
and two reuse controls. They qualify comments, class spacing, scoped downgrade,
reset, source-selected UTF16, earlier caller flags, Unicode ANY comment
termination and both literal conflicts. Native consumer comparisons forward
the actual caller flags. All 38 earlier package result records remain required.

The four-mode inventory retains its 152 source representatives and 55 caller
rows, now binding both lexical members and recording six literal conflicts.
Next, qualify caller DuplicateNames and MatchUnsetBackreference: duplicate-name
metadata/lookup, participating and unset references, source J overrides,
captures/conditions/calls, policies, validation, resources, literal conflicts
and package delivery through direct native flags. See the
[roadmap](PCRE-ROADMAP-STATUS.md).
