using System.Text;

using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Gnu;
using Icod.Expressions.Posix;
using Bre = Icod.Expressions.Bre;
using Ere = Icod.Expressions.Ere;
using Icod.Expressions.Locales;

var turkishProfile = Profiles.Get( "tr_TR.UTF-8" );
if ( turkishProfile.ToUpper( new Rune( 'i' ) ).Value != 0x130 ||
	!turkishProfile.IsCharacterClass( new Rune( 0x1c89 ), "upper" ) ||
	turkishProfile.AreCaseEquivalent( new Rune( 'I' ), new Rune( 'i' ) ) ||
	!ReferenceEquals( turkishProfile, Profiles.GetById( turkishProfile.Id ) ) ||
	(turkishProfile.Capabilities & Capabilities.StrictPosixMatching) != 0 ) {
	throw new InvalidOperationException( "Pinned immutable locale data failed in the package-only consumer." );
}
try {
	Ere.Provider.Default.Compile( "a", new() { LocaleProfile = turkishProfile } );
	throw new InvalidOperationException( "A data-only locale incorrectly enabled matching." );
} catch ( NotSupportedException ) {
	// Character data is available; locale collation is still a separate gate.
}
var pinnedUtf8 = Ere.Provider.Default.Compile( "[[:alpha:]]+", new() { LocaleProfile = Profiles.CUtf8 } ).Expression!;
if ( pinnedUtf8.Match( "é"u8.ToArray() ).Match?.ByteLength != 2 ||
	GnuRegularExpressionProvider.ForLocale( Profiles.C ).Compile( "a" ).Expression is null ) {
	throw new InvalidOperationException( "Explicit qualified profile selection failed in the package consumer." );
}

if ( typeof( GnuExtendedRegularExpressionProvider ).Assembly.GetName().Name != "Icod.Expressions" ) {
	throw new InvalidOperationException( "The package consumer loaded the wrong assembly." );
}

var provider = new GnuExtendedRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance );
var expression = provider.Compile( "(a|aa)" );
if ( !expression.IsSuccess ) {
	throw new InvalidOperationException( $"Compile failed: {expression.Diagnostic?.Code}" );
}

var text = expression.Expression!.Match( "zaa" );
if ( !text.IsSuccess || !text.IsMatch || text.Match!.Index != 1 || text.Match.Length != 2 || text.Match.Value != "aa" ) {
	throw new InvalidOperationException( "String leftmost-longest matching failed." );
}

var bytes = provider.Compile( "a+" ).Expression!.Match(
	Encoding.ASCII.GetBytes( "xxaaa" ),
	new RegularExpressionInputOptions { DecodingMode = TextDecodingMode.Bytes }
);
if ( !bytes.IsSuccess || !bytes.IsMatch || bytes.Match!.ByteIndex != 2 || bytes.Match.ByteLength != 3 ) {
	throw new InvalidOperationException( "Authoritative byte offsets failed." );
}

var newlineAlternatives = provider.Compile( "zz\nb", new() { NewlineIsAlternation = true } ).Expression!;
if ( ( await newlineAlternatives.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "bzz"u8.ToArray() ) ) ).Match?.ByteIndex != 0 ||
	newlineAlternatives.Match( "bzz" ).Match?.Value != "b" ) {
	throw new InvalidOperationException( "GNU pattern newline alternatives failed." );
}

var quotedBracket = provider.Compile( @"[\a]", new() { BackslashEscapeInBrackets = true } ).Expression!;
if ( quotedBracket.Match( @"\a" ).Match?.Index != 1 ||
	( await quotedBracket.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "\\a"u8.ToArray() ) ) ).Match?.ByteIndex != 1 ) {
	throw new InvalidOperationException( "GNU bracket backslash quoting failed." );
}

var independentAnchors = provider.Compile( "a$\n^b", new() { ContextIndependentAnchors = true, NewLineSensitive = true } ).Expression!;
if ( independentAnchors.Match( "a\nb" ).Match?.Length != 3 ||
	( await independentAnchors.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "a\nb"u8.ToArray() ) ) ).Match?.ByteLength != 3 ) {
	throw new InvalidOperationException( "GNU context-independent anchors failed." );
}

var limitedOperators = provider.Compile( "a+?|", new() { LimitedOperators = true } ).Expression!;
if ( limitedOperators.Match( "xa+?|" ).Match?.Length != 4 ||
	( await limitedOperators.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "xa+?|"u8.ToArray() ) ) ).Match?.ByteLength != 4 ) {
	throw new InvalidOperationException( "GNU limited operators failed." );
}

var literalDigits = provider.Compile( @"(a)\1", new() { DisableBackReferences = true } ).Expression!;
if ( literalDigits.Match( "a1" ).Match?.Value != "a1" ||
	( await literalDigits.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "a1"u8.ToArray() ) ) ).Match?.Captures[0].ByteLength != 1 ) {
	throw new InvalidOperationException( "GNU literal digits with backreferences disabled failed." );
}

var literalGnuOperators = provider.Compile( @"(\w\b)", new() { DisableGnuOperators = true } ).Expression!;
if ( literalGnuOperators.Match( "awb" ).Match?.Value != "wb" ||
	( await literalGnuOperators.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "awb"u8.ToArray() ) ) ).Match?.Captures[0].ByteLength != 2 ) {
	throw new InvalidOperationException( "GNU literal escapes with GNU operators disabled failed." );
}

var suppressedCaptures = provider.Compile( @"(a)\1", new() { SuppressCaptures = true } ).Expression!;
var dotAcrossLines = provider.Compile( "a.b", new() { NewLineSensitive = true, DotMatchesNewline = true } ).Expression!;
var dotWithinLines = provider.Compile( ".", new() { DotMatchesNewline = false } ).Expression!;
var bracketAcrossLines = provider.Compile( "a[^x]b", new() { NewLineSensitive = true, NegatedBracketExcludesNewline = false } ).Expression!;
var bracketWithinLines = provider.Compile( "[^x]", new() { NegatedBracketExcludesNewline = true } ).Expression!;
var classLiterals = provider.Compile( "[[:alpha:]]", new() { RecognizeCharacterClasses = false } ).Expression!;
var literalIntervals = provider.Compile( "a{2}", new() { RecognizeIntervals = false } ).Expression!;
if ( literalIntervals.Match( "a{2}" ).Match?.Value != "a{2}" ||
	provider.Compile( "a{2}" ).Expression!.Match( "aaa" ).Match?.Length != 2 ||
	GnuBasicRegularExpressionProvider.Default.Compile( @"a\{2\}", new() { RecognizeIntervals = false } ).Expression!.Match( "a{2}" ).Match?.Length != 4 ||
	( await literalIntervals.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "a{2}"u8.ToArray() ) ) ).Match?.ByteLength != 4 ) {
	throw new InvalidOperationException( "Independent GNU interval recognition failed." );
}
if ( classLiterals.Match( "a]" ).Match?.Value != "a]" ||
	provider.Compile( "[[:alpha:]]" ).Expression!.Match( "a]" ).Match?.Value != "a" ||
	!provider.Compile( "[[:bogus:]]", new() { RecognizeCharacterClasses = false } ).IsSuccess ||
	( await classLiterals.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "a]"u8.ToArray() ) ) ).Match?.ByteLength != 2 ) {
	throw new InvalidOperationException( "Independent GNU named-character-class recognition failed." );
}
if ( bracketAcrossLines.Match( "a\nb" ).Match?.Value != "a\nb" || bracketWithinLines.Match( "\n" ).IsMatch ||
	( await bracketAcrossLines.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "a\nb"u8.ToArray() ) ) ).Match?.ByteLength != 3 ||
	GnuEmacsRegularExpressionProvider.Default.Compile( "[^x]", new() { NegatedBracketExcludesNewline = true } ).Expression!.Match( "\n" ).IsMatch ) {
	throw new InvalidOperationException( "Independent GNU negated-bracket newline matching failed." );
}
if ( dotAcrossLines.Match( "a\nb" ).Match?.Value != "a\nb" || dotWithinLines.Match( "\n" ).IsMatch ||
	( await dotAcrossLines.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "a\nb"u8.ToArray() ) ) ).Match?.ByteLength != 3 ||
	GnuEmacsRegularExpressionProvider.Default.Compile( ".", new() { DotMatchesNewline = true } ).Expression!.Match( "\n" ).Match?.Length != 1 ) {
	throw new InvalidOperationException( "Independent GNU dot/newline matching failed." );
}
var suppressedText = suppressedCaptures.Match( "aa" ).Match;
var suppressedBytes = ( await suppressedCaptures.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "aa"u8.ToArray() ) ) ).Match;
if ( suppressedCaptures.CaptureCount != 1 || suppressedText?.Value != "aa" || suppressedText.Captures.Count != 0 ||
	suppressedBytes?.ByteLength != 2 || suppressedBytes.Captures.Count != 0 ) {
	throw new InvalidOperationException( "GNU capture-result suppression failed." );
}

Bre.Provider bre = Bre.Provider.Default;
Ere.Provider ere = Ere.Provider.Default;
var brePlus = await bre.CompileAsync( "a+" );
var erePlus = await ere.CompileAsync( "a+" );
if ( brePlus.Expression?.Match( "aaa+" ).Match is not { Index: 2, Value: "a+" } ||
	erePlus.Expression?.Match( "aaa+" ).Match is not { Index: 0, Value: "aaa" } ) {
	throw new InvalidOperationException( "The strict providers must interpret bare plus according to their own grammar." );
}

foreach ( var extended in new[] { false, true } ) {
	IPosixRegularExpressionProvider strictProvider = extended ? ere : bre;
	var suppressed = strictProvider.Compile( extended ? "(a|aa)(a*)" : @"\(a\)\1", new() { SuppressCaptures = true } ).Expression!;
	var input = extended ? "aaa" : "aa";
	var strictSuppressedText = suppressed.Match( input ).Match;
	var strictSuppressedBytes = ( await suppressed.MatchAsync( RegularExpressionPreparedByteInput.Prepare( Encoding.ASCII.GetBytes( input ) ) ) ).Match;
	if ( suppressed.CaptureCount != ( extended ? 2 : 1 ) || strictSuppressedText?.Value != input || strictSuppressedText.Captures.Count != 0 ||
		strictSuppressedBytes?.ByteLength != input.Length || strictSuppressedBytes.Captures.Count != 0 ) {
		throw new InvalidOperationException( "Strict POSIX capture-result suppression failed." );
	}
}
if ( ere.Compile( "a^b" ).Expression!.Match( "a^b" ).IsMatch ||
	ere.Compile( "a$b" ).Expression!.Match( "a$b" ).IsMatch ||
	!ere.Compile( "a$\n^b", new() { NewLineSensitive = true } ).Expression!.Match( "a\nb" ).IsMatch ) {
	throw new InvalidOperationException( "POSIX ERE anchors failed." );
}
if ( !bre.Compile( @"\(ab\)\1" ).Expression!.Match( "abab" ).IsMatch ||
	ere.Compile( @"\w" ).IsSuccess ||
	bre.Compile( @"\w" ).IsSuccess ) {
	throw new InvalidOperationException( "POSIX grammar separation failed." );
}

var posixCaptures = ere.Compile( "(a|aa)(a*)" ).Expression!.Match( "aaa" ).Match!;
var gnuCaptures = provider.Compile( "(a|aa)(a*)" ).Expression!.Match( "aaa" ).Match!;
if ( posixCaptures.Captures[0].Value != "aa" || posixCaptures.Captures[1].Value != "a" ||
	gnuCaptures.Captures[0].Value != "a" || gnuCaptures.Captures[1].Value != "aa" ) {
	throw new InvalidOperationException( "POSIX and GNU capture selection failed." );
}
var repeated = ere.Compile( "((a)|b)*" ).Expression!;
var repeatedBytes = RegularExpressionPreparedByteInput.Prepare( Encoding.ASCII.GetBytes( "ab" ) );
var repeatedMatch = ( await repeated.MatchAsync( repeatedBytes ) ).Match!;
if ( repeatedMatch.Captures[0].ByteIndex != 1 || repeatedMatch.Captures[1].Success ||
	bre.Compile( @"\(a\(b\)*\)*\2" ).Expression!.Match( "abab" ).IsMatch ) {
	throw new InvalidOperationException( "POSIX repeated-capture scope failed." );
}

var foldedBre = bre.Compile( @"^\([ab]*\)\1$", new() { IgnoreCase = true } ).Expression!;
var foldedReference = ( await foldedBre.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "abAB"u8.ToArray() ) ) ).Match;
var foldedCaptures = ere.Compile( "(a|aa)(a*)", new() { IgnoreCase = true } ).Expression!.Match( "aAa" ).Match;
if ( foldedReference is null || !foldedReference.Value.Span.SequenceEqual( "abAB"u8 ) ||
	!foldedReference.Captures[0].Value.Span.SequenceEqual( "ab"u8 ) ||
	foldedCaptures?.Captures[0].Value != "aA" || foldedCaptures.Captures[1].Value != "a" ) {
	throw new InvalidOperationException( "POSIX case-insensitive references or original captures failed." );
}

var strictFold = new PosixRegularExpressionOptions { IgnoreCase = true };
var exactReference = bre.Compile( @"^\(.*\)\1$", strictFold ).Expression!;
var originalCase = await exactReference.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "éAéa"u8.ToArray() ) );
var differentCase = exactReference.Match( "éÉ" );
var scalarRange = ere.Compile( "^[À-Ö]$", strictFold ).Expression!;
var malformed = ere.Compile( "😀[a-[.ch.]]a{3,2}" );
if ( originalCase.Match?.ByteLength != 6 || !originalCase.Match.Captures[0].Value.Span.SequenceEqual( "éA"u8 ) ||
	!differentCase.IsSuccess || differentCase.IsMatch || !scalarRange.Match( "É" ).IsMatch || scalarRange.Match( "é" ).IsMatch ||
	malformed.Diagnostic?.Code != RegularExpressionDiagnosticCode.UnsupportedCollatingElement || malformed.Diagnostic.PatternIndex != 5 ) {
	throw new InvalidOperationException( "Strict C-locale matching or diagnostic precedence failed." );
}
var unicodeLocale = strictFold with { Locale = Locale.CUtf8 };
var utf8Reference = bre.Compile( @"^\([[:alpha:]]\)\1$", unicodeLocale ).Expression!;
var utf8Pair = await utf8Reference.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "Kk"u8.ToArray() ) );
var utf8Interval = await ere.CompileAsync( "^[À-Ö]$", unicodeLocale );
if ( strictFold.Locale != Locale.C || utf8Pair.Match?.ByteLength != 4 ||
	!utf8Pair.Match.Captures[0].Value.Span.SequenceEqual( "K"u8 ) ||
	!utf8Interval.Expression!.Match( "é" ).IsMatch || scalarRange.Match( "é" ).IsMatch ) {
	throw new InvalidOperationException( "The opt-in C.UTF-8 locale did not preserve case closure, source bytes or C defaults." );
}

var shortest = ere.Compile( "(a+?)(a*)" ).Expression!.Match( "aaa" ).Match!;
var minimum = ere.Compile( "a+", new() { Minimal = true } ).Expression!.Match( "aaa" ).Match!;
var inverted = ere.Compile( "a+?", new() { Minimal = true } ).Expression!.Match( "aaa" ).Match!;
var span = ere.Compile( "([ab]{6}|a)*?b" ).Expression!.Match( "aaaabbbb" ).Match!;
if ( shortest.Captures[0].Length != 1 || shortest.Captures[1].Length != 2 ||
	minimum.Length != 1 || inverted.Length != 3 || span.Length != 5 ) {
	throw new InvalidOperationException( "Issue 8 shortest repetition or REG_MINIMAL behavior failed." );
}
var innerShortest = ere.Compile( "(a{1,2}?){2,3}b" ).Expression!;
var outerShortest = ere.Compile( "(a{1,2}?){2,3}b", new() { Minimal = true } ).Expression!;
var split = innerShortest.Match( "aaaaab" ).Match;
var reversedSplit = ( await outerShortest.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "aaaaab"u8.ToArray() ) ) ).Match;
if ( split?.Length != 6 || split.Captures[0].Index != 3 || split.Captures[0].Value != "aa" ||
	reversedSplit?.ByteLength != 6 || reversedSplit.Captures[0].ByteIndex != 4 || reversedSplit.Captures[0].ByteLength != 1 ) {
	throw new InvalidOperationException( "Mixed shortest and greedy repetitions selected the wrong final capture." );
}
if ( !ere.Compile( "[A-z]", new() { IgnoreCase = true } ).Expression!.Match( "_" ).IsMatch ||
	!ere.Compile( "[Z-a]", new() { IgnoreCase = true } ).Expression!.Match( "z" ).IsMatch ||
	!bre.Compile( @"\]" ).Expression!.Match( "]" ).IsMatch ||
	bre.Compile( @"a\+" ).Expression!.Match( "a+" ).Match!.Length != 2 ) {
	throw new InvalidOperationException( "POSIX bracket case closure or BRE literal quoting failed." );
}
foreach ( IPosixRegularExpressionProvider strictProvider in new IPosixRegularExpressionProvider[] {
	bre, ere
} ) {
	var bounded = strictProvider.Compile( "z", new() { MaximumMatchStates = 2 } ).Expression!;
	var anchored = strictProvider.Compile( "^a$" ).Expression!;
	var internalLine = strictProvider.Compile( "^a$", new() { NewLineSensitive = true } ).Expression!;
	var lineMatch = await internalLine.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "x\na\nx"u8.ToArray() ),
		new() { NotBeginningOfLine = true, NotEndOfLine = true } );
	var prefixMatch = await strictProvider.Compile( "ab$" ).Expression!.MatchAsync(
		RegularExpressionPreparedByteInput.Prepare( "abxab"u8.ToArray() ), new() { NotEndOfLine = true } );
	if ( anchored.Match( "a", new() { NotBeginningOfLine = true } ).IsMatch ||
		anchored.Match( "a", new() { NotEndOfLine = true } ).IsMatch ||
		!lineMatch.IsSuccess || lineMatch.Match?.ByteIndex != 2 || !prefixMatch.IsSuccess || prefixMatch.IsMatch ) {
		throw new InvalidOperationException( "POSIX execution boundary flags failed." );
	}
	var failedText = bounded.Match( "aaaa" );
	var failedPrepared = await bounded.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "aaaa"u8.ToArray() ) );
	if ( failedText.IsSuccess || failedText.Match is not null ||
		failedText.Diagnostic?.Code != RegularExpressionDiagnosticCode.MatchResourceLimitExceeded ||
		failedPrepared.IsSuccess || failedPrepared.Match is not null ||
		failedPrepared.Diagnostic?.Code != RegularExpressionDiagnosticCode.MatchResourceLimitExceeded ||
		bounded.Match( "z" ).Match?.Value != "z" ||
		strictProvider.Compile( "z", new() { MaximumMatchStates = 3 } ).Expression!.Match( "xz" ).Match?.Index != 1 ) {
		throw new InvalidOperationException( "POSIX search-start budget accounting failed." );
	}
}
var plusSpellingBasic = GnuBasicRegularExpressionProvider.Default.Compile( "a+", new() { BackslashPlusQuestionMark = false } ).Expression!;
var plusSpellingExtended = GnuExtendedRegularExpressionProvider.Default.Compile( @"a\+", new() { BackslashPlusQuestionMark = true } ).Expression!;
var plusSpellingInput = RegularExpressionPreparedByteInput.Prepare( "aaa"u8.ToArray() );
if ( plusSpellingBasic.Match( "aaa" ).Match?.Length != 3 ||
	( await plusSpellingExtended.MatchAsync( plusSpellingInput ) ).Match?.ByteLength != 3 ||
	GnuBasicRegularExpressionProvider.Default.Compile( "a+" ).Expression!.Match( "aaa" ).IsMatch ||
	GnuExtendedRegularExpressionProvider.Default.Compile( @"a\+" ).Expression!.Match( "aaa" ).IsMatch ) {
	throw new InvalidOperationException( "GNU plus/question-mark spelling failed." );
}
var intervalBracesBasic = GnuBasicRegularExpressionProvider.Default.Compile( "a{2}", new() { BareIntervalBraces = true } ).Expression!;
var intervalBracesExtended = GnuExtendedRegularExpressionProvider.Default.Compile( @"a\{2\}", new() { BareIntervalBraces = false } ).Expression!;
var intervalBracesInput = RegularExpressionPreparedByteInput.Prepare( "aaa"u8.ToArray() );
if ( intervalBracesBasic.Match( "aaa" ).Match?.Length != 2 ||
	( await intervalBracesExtended.MatchAsync( intervalBracesInput ) ).Match?.ByteLength != 2 ||
	GnuBasicRegularExpressionProvider.Default.Compile( "a{2}" ).Expression!.Match( "aaa" ).IsMatch ||
	GnuExtendedRegularExpressionProvider.Default.Compile( @"a\{2\}" ).Expression!.Match( "aaa" ).IsMatch ) {
	throw new InvalidOperationException( "GNU interval-brace spelling failed." );
}
var groupParenthesesBasic = GnuBasicRegularExpressionProvider.Default.Compile( @"(ab)\1", new() { BareGroupParentheses = true } ).Expression!;
var groupParenthesesExtended = GnuExtendedRegularExpressionProvider.Default.Compile( @"\(ab\)\1", new() { BareGroupParentheses = false } ).Expression!;
var groupParenthesesInput = RegularExpressionPreparedByteInput.Prepare( "abab"u8.ToArray() );
if ( groupParenthesesBasic.CaptureCount != 1 || groupParenthesesBasic.Match( "abab" ).Match?.Captures[0].Value != "ab" ||
	( await groupParenthesesExtended.MatchAsync( groupParenthesesInput ) ).Match?.ByteLength != 4 ||
	GnuBasicRegularExpressionProvider.Default.Compile( "(ab)" ).Expression!.CaptureCount != 0 ||
	GnuExtendedRegularExpressionProvider.Default.Compile( @"\(ab\)" ).Expression!.CaptureCount != 0 ) {
	throw new InvalidOperationException( "GNU group-parenthesis spelling failed." );
}
var alternationBarsBasic = GnuBasicRegularExpressionProvider.Default.Compile( "a|bb", new() { BareAlternationBar = true } ).Expression!;
var alternationBarsExtended = GnuExtendedRegularExpressionProvider.Default.Compile( @"a\|bb", new() { BareAlternationBar = false } ).Expression!;
var alternationBarsInput = RegularExpressionPreparedByteInput.Prepare( "bb"u8.ToArray() );
if ( alternationBarsBasic.Match( "bb" ).Match?.Length != 2 ||
	( await alternationBarsExtended.MatchAsync( alternationBarsInput ) ).Match?.ByteLength != 2 ||
	GnuBasicRegularExpressionProvider.Default.Compile( "a|bb" ).Expression!.Match( "bb" ).IsMatch ||
	GnuExtendedRegularExpressionProvider.Default.Compile( @"a\|bb" ).Expression!.Match( "bb" ).IsMatch ) {
	throw new InvalidOperationException( "GNU alternation-bar spelling failed." );
}
var unmatchedParenthesesBasic = GnuBasicRegularExpressionProvider.Default.Compile( @"\)", new() { UnmatchedRightParenIsLiteral = true } ).Expression!;
var unmatchedParenthesesExtended = GnuExtendedRegularExpressionProvider.Default.Compile( ")", new() { UnmatchedRightParenIsLiteral = false } );
var unmatchedParenthesesInput = RegularExpressionPreparedByteInput.Prepare( ")"u8.ToArray() );
if ( ( await unmatchedParenthesesBasic.MatchAsync( unmatchedParenthesesInput ) ).Match?.ByteLength != 1 ||
	unmatchedParenthesesExtended.IsSuccess || unmatchedParenthesesExtended.Diagnostic?.Code != RegularExpressionDiagnosticCode.UnmatchedClosingSubexpression ||
	GnuBasicRegularExpressionProvider.Default.Compile( @"\)" ).IsSuccess ||
	GnuExtendedRegularExpressionProvider.Default.Compile( ")" ).Expression!.Match( ")" ).Match?.Value != ")" ) {
	throw new InvalidOperationException( "GNU unmatched-parenthesis policy failed." );
}
var invalidIntervalsBasic = GnuBasicRegularExpressionProvider.Default.Compile( @"a\{x\}", new() { InvalidIntervalIsOrdinary = true } ).Expression!;
var invalidIntervalsExtended = GnuExtendedRegularExpressionProvider.Default.Compile( "a{x}", new() { InvalidIntervalIsOrdinary = false } );
var invalidIntervalsInput = RegularExpressionPreparedByteInput.Prepare( "a{x}"u8.ToArray() );
if ( ( await invalidIntervalsBasic.MatchAsync( invalidIntervalsInput ) ).Match?.ByteLength != 4 ||
	invalidIntervalsBasic.Match( "a{x}" ).Match?.Value != "a{x}" ||
	invalidIntervalsExtended.IsSuccess || invalidIntervalsExtended.Diagnostic?.Code != RegularExpressionDiagnosticCode.InvalidInterval ||
	GnuBasicRegularExpressionProvider.Default.Compile( @"a\{x\}" ).IsSuccess ||
	GnuExtendedRegularExpressionProvider.Default.Compile( "a{x}" ).Expression!.Match( "a{x}" ).Match?.Value != "a{x}" ) {
	throw new InvalidOperationException( "GNU invalid-interval policy failed." );
}
var repetitionContextsBasic = GnuBasicRegularExpressionProvider.Default.Compile( "*a", new() { ContextIndependentOperators = true, RejectLeadingOperators = false, RejectInvalidDuplicate = false } ).Expression!;
var repetitionContextsExtended = GnuExtendedRegularExpressionProvider.Default.Compile( "*a", new() { ContextIndependentOperators = false, RejectLeadingOperators = true, RejectInvalidDuplicate = false } );
var repetitionContextsEmacs = GnuEmacsRegularExpressionProvider.Default.Compile( "a**", new() { RejectInvalidDuplicate = true } );
var repetitionContextsPlus = GnuExtendedRegularExpressionProvider.Default.Compile( "a*+", new() { RejectInvalidDuplicate = true } ).Expression!;
var repetitionContextsInput = RegularExpressionPreparedByteInput.Prepare( "*a"u8.ToArray() );
if ( ( await repetitionContextsBasic.MatchAsync( repetitionContextsInput ) ).Match?.ByteIndex != 1 ||
	repetitionContextsBasic.Match( "*a" ).Match?.Value != "a" || repetitionContextsExtended.IsSuccess || repetitionContextsEmacs.IsSuccess ||
	repetitionContextsExtended.Diagnostic?.Code != RegularExpressionDiagnosticCode.InvalidRepetitionOperator ||
	repetitionContextsEmacs.Diagnostic?.Code != RegularExpressionDiagnosticCode.InvalidRepetitionOperator ||
	repetitionContextsPlus.Match( "aaa" ).Match?.Length != 3 ||
	GnuBasicRegularExpressionProvider.Default.Compile( "*a" ).Expression!.Match( "*a" ).Match?.Value != "*a" ) {
	throw new InvalidOperationException( "GNU repetition-context policies failed." );
}
var canonicalProfileValues = new[] {
	GnuRegexProfiles.Emacs, GnuRegexProfiles.Awk, GnuRegexProfiles.GnuAwk, GnuRegexProfiles.PosixAwk,
	GnuRegexProfiles.Grep, GnuRegexProfiles.Egrep, GnuRegexProfiles.PosixEgrep, GnuRegexProfiles.Ed, GnuRegexProfiles.Sed,
	GnuRegexProfiles.PosixBasic, GnuRegexProfiles.PosixMinimalBasic, GnuRegexProfiles.PosixExtended, GnuRegexProfiles.PosixMinimalExtended
};
IGnuRegularExpressionProvider canonicalProvider = GnuRegularExpressionProvider.Default;
foreach ( var canonicalProfile in canonicalProfileValues ) {
	if ( canonicalProvider.Compile( "a", canonicalProfile ).Expression?.Match( "a" ).Match?.Value != "a" ) {
		throw new InvalidOperationException( "Canonical GNU profile package surface failed." );
	}
}
var canonicalAwk = canonicalProvider.Compile( @"(a)\1", GnuRegexProfiles.Awk with { IgnoreCase = true } ).Expression!;
var canonicalGrep = canonicalProvider.Compile( "x\nz", GnuRegexProfiles.Grep ).Expression!;
var canonicalNul = canonicalProvider.Compile( ".", GnuRegexProfiles.Emacs ).Expression!;
if ( canonicalAwk.Match( "A1" ).Match?.Captures[0].Value != "A" ||
	( await canonicalGrep.MatchAsync( RegularExpressionPreparedByteInput.Prepare( "z"u8.ToArray() ) ) ).Match?.ByteLength != 1 ||
	canonicalNul.Match( new byte[] { 0 } ).Match?.ByteLength != 1 ||
	canonicalProvider.Compile( ".", GnuRegexProfiles.Emacs with { DotMatchesNull = false } ).Expression!.Match( "\0" ).IsMatch ||
	!ReferenceEquals( GnuRegexProfiles.PosixEgrep, GnuRegexProfiles.Egrep ) || !ReferenceEquals( GnuRegexProfiles.Ed, GnuRegexProfiles.PosixBasic ) ||
	!ReferenceEquals( GnuRegexProfiles.Sed, GnuRegexProfiles.PosixBasic ) || GnuRegexProfiles.GnulibRevision != "fb7312fa8d3df29f0ca0678f669b9a5b88a078ec" ) {
	throw new InvalidOperationException( "Canonical GNU profile package semantics failed." );
}
var siblingReference = canonicalProvider.Compile( @"(a)|b\1", GnuRegexProfiles.PosixExtended );
var afterAlternation = await canonicalProvider.CompileAsync( @"((a)|b)\2", GnuRegexProfiles.PosixExtended );
if ( siblingReference.IsSuccess || siblingReference.Diagnostic?.Code != RegularExpressionDiagnosticCode.InvalidBackReference ||
	siblingReference.Diagnostic.PatternIndex != 5 || afterAlternation.Expression?.Match( "aa" ).Match?.Value != "aa" ) {
	throw new InvalidOperationException( "GNU backreference scope across alternatives failed." );
}
var customLines = GnuRegexProfiles.PosixExtended with {
	LineSeparator = new Rune( 0xf00ff ), NewlineAnchors = true, DotMatchesNewline = false, NegatedBracketExcludesNewline = true
};
var acrossBytes = canonicalProvider.Compile( "a.[^x]b", customLines ).Expression!;
var atBoundary = canonicalProvider.Compile( "a$|^b", customLines ).Expression!;
byte[] preserved = [(byte)'a', 0xff, 0xff, (byte)'b'];
var encodedSeparator = RegularExpressionPreparedByteInput.Prepare( "a\U000F00FFb"u8.ToArray() );
var falseBoundary = atBoundary.Match( preserved );
if ( ( await acrossBytes.MatchAsync( RegularExpressionPreparedByteInput.Prepare( preserved ) ) ).Match?.ByteLength != 4 ||
	!falseBoundary.IsSuccess || falseBoundary.IsMatch || ( await atBoundary.MatchAsync( encodedSeparator ) ).Match?.ByteIndex != 0 ) {
	throw new InvalidOperationException( "Preserved UTF-8 bytes must remain distinct from custom line separators." );
}
Console.WriteLine( $"Icod.Expressions package smoke passed on {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}." );
