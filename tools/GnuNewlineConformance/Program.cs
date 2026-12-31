using System.Diagnostics;
using System.Globalization;
using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Conformance;
using Icod.Expressions.Gnu;
using Icod.Expressions.Gnu.Conformance;

if ( args.Length != 2 || args[0] is not ( "--oracle" or "--brackets-oracle" or "--anchors-oracle" or "--limited-oracle" or "--references-oracle" or "--operators-oracle" or "--captures-oracle" or "--dot-oracle" or "--negated-newline-oracle" or "--classes-oracle" or "--intervals-oracle" or "--plus-question-oracle" or "--interval-braces-oracle" or "--group-parentheses-oracle" or "--alternation-bars-oracle" or "--unmatched-parentheses-oracle" or "--invalid-intervals-oracle" or "--repetition-contexts-oracle" or "--profiles-oracle" or "--profile-captures-oracle" or "--byte-domain-oracle" or "--word-domain-oracle" or "--anchor-search-oracle" or "--bracket-domain-oracle" or "--collating-names-oracle" ) ) { throw new ArgumentException( "Expected --oracle, --brackets-oracle, --anchors-oracle, --limited-oracle, --references-oracle, --operators-oracle, --captures-oracle, --dot-oracle, --negated-newline-oracle, --classes-oracle or --intervals-oracle, --plus-question-oracle, --interval-braces-oracle, --group-parentheses-oracle, --alternation-bars-oracle, --unmatched-parentheses-oracle, --invalid-intervals-oracle or --repetition-contexts-oracle or --profiles-oracle or --profile-captures-oracle or --byte-domain-oracle or --word-domain-oracle or --anchor-search-oracle or --bracket-domain-oracle or --collating-names-oracle followed by the GNU oracle executable." ); }
var executable = Path.GetFullPath( args[1] );
if ( args[0] == "--bracket-domain-oracle" ) { await BracketDomainQualification.Verify( executable, Invoke ); return; }
if ( args[0] == "--collating-names-oracle" ) { await CollatingNameQualification.Verify( executable, Invoke ); return; }
if ( args[0] == "--profiles-oracle" ) { await VerifyCanonicalProfiles( executable ); await VerifyProfileCaptures( executable ); await ByteDomainQualification.Verify( executable, Invoke ); await WordDomainQualification.Verify( executable, Invoke ); await AnchorSearchQualification.Verify( executable, Invoke ); await BracketDomainQualification.Verify( executable, Invoke ); await CollatingNameQualification.Verify( executable, Invoke ); return; }
if ( args[0] == "--anchor-search-oracle" ) { await AnchorSearchQualification.Verify( executable, Invoke ); return; }
if ( args[0] == "--profile-captures-oracle" ) { await VerifyProfileCaptures( executable ); return; }
if ( args[0] == "--byte-domain-oracle" ) { await ByteDomainQualification.Verify( executable, Invoke ); return; }
if ( args[0] == "--word-domain-oracle" ) { await WordDomainQualification.Verify( executable, Invoke ); return; }
if ( args[0] == "--repetition-contexts-oracle" ) { await VerifyRepetitionContexts( executable ); return; }
if ( args[0] == "--plus-question-oracle" ) {
	await VerifyPlusQuestion( executable );
	return;
}
if ( args[0] == "--interval-braces-oracle" ) {
	await VerifyIntervalBraces( executable );
	return;
}
if ( args[0] == "--group-parentheses-oracle" ) {
	await VerifyGroupParentheses( executable );
	return;
}
if ( args[0] == "--alternation-bars-oracle" ) {
	await VerifyAlternationBars( executable );
	return;
}
if ( args[0] == "--unmatched-parentheses-oracle" ) {
	await VerifyUnmatchedParentheses( executable );
	return;
}
if ( args[0] == "--invalid-intervals-oracle" ) {
	await VerifyInvalidIntervals( executable );
	return;
}
if ( args[0] == "--intervals-oracle" ) {
	await VerifyIntervals( executable );
	return;
}
if ( args[0] == "--classes-oracle" ) {
	await VerifyCharacterClasses( executable );
	return;
}
if ( args[0] == "--negated-newline-oracle" ) {
	await VerifyNegatedNewline( executable );
	return;
}
if ( args[0] == "--dot-oracle" ) {
	await VerifyDotNewline( executable );
	return;
}
if ( args[0] == "--captures-oracle" ) {
	await VerifyCaptures( executable );
	return;
}
if ( args[0] == "--operators-oracle" ) {
	await VerifyOperators( executable );
	return;
}
if ( args[0] == "--references-oracle" ) {
	await VerifyReferences( executable );
	return;
}
if ( args[0] == "--limited-oracle" ) {
	await VerifyLimited( executable );
	return;
}
if ( args[0] == "--anchors-oracle" ) {
	await VerifyAnchors( executable );
	return;
}
if ( args[0] == "--brackets-oracle" ) {
	await VerifyBrackets( executable );
	return;
}
using var source = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "newline-alternation.jsonl" ) );
var corpus = GnuNewlineCorpus.Read( source );
foreach ( var item in corpus ) {
	var observed = await Invoke( executable, [item.Syntax, item.NewlineIsAlternation ? "1" : "0", item.NewLineSensitive ? "1" : "0", item.Pattern, item.Input] );
	if ( observed == "compile-error" ) { throw new InvalidOperationException( $"GNU oracle rejected {item.Id}." ); }
	int[][] spans = observed == "no-match" ? [] : observed.Split( ';' )
		.Select( span => span.Split( ',' ).Select( value => Int32.Parse( value, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
	if ( !PosixAnchorCorpus.SameSpans( item.Expected, spans ) ) {
		throw new InvalidOperationException( $"GNU newline result changed for {item.Id}: {observed}. Review before changing expectations." );
	}
	Console.WriteLine( $"{item.Id} GNU newline alternative result verified." );
}
Console.WriteLine( $"{corpus.Count}/{corpus.Count} GNU newline alternation observations verified in the C locale." );

static async Task VerifyBrackets( string executable ) {
	using var source = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "bracket-quoting.jsonl" ) );
	var corpus = GnuBracketCorpus.Read( source );
	foreach ( var item in corpus ) {
		var observed = await Invoke( executable, [item.Syntax, item.NewlineIsAlternation ? "1" : "0", item.NewLineSensitive ? "1" : "0",
			item.Pattern, item.Input, item.BackslashEscapeInBrackets ? "1" : "0"] );
		int[][]? spans = observed == "compile-error" ? null : observed == "no-match" ? [] : observed.Split( ';' )
			.Select( span => span.Split( ',' ).Select( value => Int32.Parse( value, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
		if ( ( item.Expected is null ) != ( spans is null ) ||
			( item.Expected is not null && spans is not null && !PosixAnchorCorpus.SameSpans( item.Expected, spans ) ) ) {
			throw new InvalidOperationException( $"GNU bracket result changed for {item.Id}: {observed}. Review before changing expectations." );
		}
		Console.WriteLine( $"{item.Id} GNU bracket quoting result verified." );
	}
	Console.WriteLine( $"{corpus.Count}/{corpus.Count} GNU bracket quoting observations verified in the C locale." );
}

static async Task VerifyAnchors( string executable ) {
	using var source = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "context-independent-anchors.jsonl" ) );
	var corpus = GnuAnchorCorpus.Read( source );
	foreach ( var item in corpus ) {
		var observed = await Invoke( executable, [item.Syntax, item.NewlineIsAlternation ? "1" : "0", item.NewLineSensitive ? "1" : "0",
			item.Pattern, item.Input, item.BackslashEscapeInBrackets ? "1" : "0", item.ContextIndependentAnchors ? "1" : "0"] );
		if ( observed == "compile-error" ) { throw new InvalidOperationException( $"GNU oracle rejected {item.Id}." ); }
		int[][] spans = observed == "no-match" ? [] : observed.Split( ';' )
			.Select( span => span.Split( ',' ).Select( value => Int32.Parse( value, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
		if ( !PosixAnchorCorpus.SameSpans( item.Expected, spans ) ) {
			throw new InvalidOperationException( $"GNU anchor result changed for {item.Id}: {observed}. Review before changing expectations." );
		}
		Console.WriteLine( $"{item.Id} GNU anchor result verified." );
	}
	Console.WriteLine( $"{corpus.Count}/{corpus.Count} GNU context-independent anchor observations verified in the C locale." );
}

static async Task VerifyLimited( string executable ) {
	using var source = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "limited-operators.jsonl" ) );
	var corpus = GnuLimitedCorpus.Read( source );
	foreach ( var item in corpus ) {
		var observed = await Invoke( executable, [item.Syntax, item.NewlineIsAlternation ? "1" : "0", item.NewLineSensitive ? "1" : "0",
			item.Pattern, item.Input, item.BackslashEscapeInBrackets ? "1" : "0", item.ContextIndependentAnchors ? "1" : "0", item.LimitedOperators ? "1" : "0"] );
		int[][]? spans = observed == "compile-error" ? null : observed == "no-match" ? [] : observed.Split( ';' )
			.Select( span => span.Split( ',' ).Select( value => Int32.Parse( value, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
		if ( ( item.Expected is null ) != ( spans is null ) ||
			( item.Expected is not null && spans is not null && !PosixAnchorCorpus.SameSpans( item.Expected, spans ) ) ) {
			throw new InvalidOperationException( $"GNU limited-operator result changed for {item.Id}: {observed}. Review before changing expectations." );
		}
		Console.WriteLine( $"{item.Id} GNU limited-operator result verified." );
	}
	Console.WriteLine( $"{corpus.Count}/{corpus.Count} GNU limited-operator observations verified in the C locale." );
}

static async Task VerifyReferences( string executable ) {
	using var source = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "backreference-control.jsonl" ) );
	var corpus = GnuBackReferenceCorpus.Read( source );
	foreach ( var item in corpus ) {
		var observed = await Invoke( executable, [item.Syntax, item.NewlineIsAlternation ? "1" : "0", item.NewLineSensitive ? "1" : "0",
			item.Pattern, item.Input, item.BackslashEscapeInBrackets ? "1" : "0", item.ContextIndependentAnchors ? "1" : "0", item.LimitedOperators ? "1" : "0", item.DisableBackReferences ? "1" : "0"] );
		int[][]? spans = observed == "compile-error" ? null : observed == "no-match" ? [] : observed.Split( ';' )
			.Select( span => span.Split( ',' ).Select( value => Int32.Parse( value, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
		if ( ( item.Expected is null ) != ( spans is null ) ||
			( item.Expected is not null && spans is not null && !PosixAnchorCorpus.SameSpans( item.Expected, spans ) ) ) {
			throw new InvalidOperationException( $"GNU backreference-control result changed for {item.Id}: {observed}. Review before changing expectations." );
		}
		Console.WriteLine( $"{item.Id} GNU backreference-control result verified." );
	}
	Console.WriteLine( $"{corpus.Count}/{corpus.Count} GNU backreference-control observations verified in the C locale." );
}

static async Task VerifyOperators( string executable ) {
	using var source = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "gnu-operator-control.jsonl" ) );
	var corpus = GnuOperatorCorpus.Read( source );
	foreach ( var item in corpus ) {
		var observed = await Invoke( executable, [item.Syntax, item.NewlineIsAlternation ? "1" : "0", item.NewLineSensitive ? "1" : "0",
			item.Pattern, item.Input, item.BackslashEscapeInBrackets ? "1" : "0", item.ContextIndependentAnchors ? "1" : "0", item.LimitedOperators ? "1" : "0", item.DisableBackReferences ? "1" : "0", item.DisableGnuOperators ? "1" : "0"] );
		int[][]? spans = observed == "compile-error" ? null : observed == "no-match" ? [] : observed.Split( ';' )
			.Select( span => span.Split( ',' ).Select( value => Int32.Parse( value, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
		if ( ( item.Expected is null ) != ( spans is null ) ||
			( item.Expected is not null && spans is not null && !PosixAnchorCorpus.SameSpans( item.Expected, spans ) ) ) {
			throw new InvalidOperationException( $"GNU operator-control result changed for {item.Id}: {observed}. Review before changing expectations." );
		}
		Console.WriteLine( $"{item.Id} GNU operator-control result verified." );
	}
	Console.WriteLine( $"{corpus.Count}/{corpus.Count} GNU operator-control observations verified in the C locale." );
}

static async Task VerifyCaptures( string executable ) {
	using var source = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "capture-results.jsonl" ) );
	var corpus = GnuCaptureResultCorpus.Read( source );
	foreach ( var item in corpus ) {
		var observed = await Invoke( executable, [item.Syntax, item.NewlineIsAlternation ? "1" : "0", item.NewLineSensitive ? "1" : "0",
			item.Pattern, item.Input, item.BackslashEscapeInBrackets ? "1" : "0", item.ContextIndependentAnchors ? "1" : "0", item.LimitedOperators ? "1" : "0", item.DisableBackReferences ? "1" : "0", item.DisableGnuOperators ? "1" : "0", item.SuppressCaptures ? "1" : "0"] );
		int[][]? spans = observed == "compile-error" ? null : observed == "no-match" ? [] : observed.Split( ';' )
			.Select( span => span.Split( ',' ).Select( value => Int32.Parse( value, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
		if ( ( item.Expected is null ) != ( spans is null ) ||
			( item.Expected is not null && spans is not null && !PosixAnchorCorpus.SameSpans( item.Expected, spans ) ) ) {
			throw new InvalidOperationException( $"GNU capture-result result changed for {item.Id}: {observed}. Review before changing expectations." );
		}
		Console.WriteLine( $"{item.Id} GNU capture-result result verified." );
	}
	Console.WriteLine( $"{corpus.Count}/{corpus.Count} GNU capture-result observations verified in the C locale." );
}

static async Task VerifyDotNewline( string executable ) {
	using var source = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "dot-newline.jsonl" ) );
	var corpus = GnuDotNewlineCorpus.Read( source );
	foreach ( var item in corpus ) {
		var observed = await Invoke( executable, [item.Syntax, item.NewlineIsAlternation ? "1" : "0", item.NewLineSensitive ? "1" : "0",
			item.Pattern, item.Input, "0", "0", "0", "0", "0", item.SuppressCaptures ? "1" : "0",
			item.DotMatchesNewline is null ? "-" : item.DotMatchesNewline.Value ? "1" : "0"] );
		if ( observed == "compile-error" ) { throw new InvalidOperationException( $"GNU oracle rejected {item.Id}." ); }
		int[][] spans = observed == "no-match" ? [] : observed.Split( ';' )
			.Select( span => span.Split( ',' ).Select( value => Int32.Parse( value, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
		if ( !PosixAnchorCorpus.SameSpans( item.Expected, spans ) ) {
			throw new InvalidOperationException( $"GNU dot/newline result changed for {item.Id}: {observed}. Review before changing expectations." );
		}
		Console.WriteLine( $"{item.Id} GNU dot/newline result verified." );
	}
	Console.WriteLine( $"{corpus.Count}/{corpus.Count} GNU dot/newline observations verified in the C locale." );
}

static async Task VerifyNegatedNewline( string executable ) {
	using var source = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "negated-bracket-newline.jsonl" ) );
	var corpus = GnuNegatedNewlineCorpus.Read( source );
	foreach ( var item in corpus ) {
		var observed = await Invoke( executable, [item.Syntax, item.NewlineIsAlternation ? "1" : "0", item.NewLineSensitive ? "1" : "0",
			item.Pattern, item.Input, "0", "0", "0", "0", "0", item.SuppressCaptures ? "1" : "0",
			item.DotMatchesNewline is null ? "-" : item.DotMatchesNewline.Value ? "1" : "0",
			item.NegatedBracketExcludesNewline is null ? "-" : item.NegatedBracketExcludesNewline.Value ? "1" : "0"] );
		if ( observed == "compile-error" ) { throw new InvalidOperationException( $"GNU oracle rejected {item.Id}." ); }
		int[][] spans = observed == "no-match" ? [] : observed.Split( ';' )
			.Select( span => span.Split( ',' ).Select( value => Int32.Parse( value, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
		if ( !PosixAnchorCorpus.SameSpans( item.Expected, spans ) ) {
			throw new InvalidOperationException( $"GNU negated-bracket newline result changed for {item.Id}: {observed}. Review before changing expectations." );
		}
		Console.WriteLine( $"{item.Id} GNU negated-bracket newline result verified." );
	}
	Console.WriteLine( $"{corpus.Count}/{corpus.Count} GNU negated-bracket newline observations verified in the C locale." );
}

static async Task VerifyCharacterClasses( string executable ) {
	using var source = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "character-class-recognition.jsonl" ) );
	var corpus = GnuCharacterClassCorpus.Read( source );
	foreach ( var item in corpus ) {
		var observed = await Invoke( executable, [item.Syntax, "0", "0", item.Pattern, item.Input,
			"0", "0", "0", "0", "0", item.SuppressCaptures ? "1" : "0", "-", "-", item.RecognizeCharacterClasses ? "1" : "0"] );
		int[][]? spans = observed == "compile-error" ? null : observed == "no-match" ? [] : observed.Split( ';' )
			.Select( span => span.Split( ',' ).Select( value => Int32.Parse( value, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
		if ( ( item.Expected is null ) != ( spans is null ) ||
			( item.Expected is not null && spans is not null && !PosixAnchorCorpus.SameSpans( item.Expected, spans ) ) ) {
			throw new InvalidOperationException( $"GNU character-class result changed for {item.Id}: {observed}. Review before changing expectations." );
		}
		Console.WriteLine( $"{item.Id} GNU character-class result verified." );
	}
	Console.WriteLine( $"{corpus.Count}/{corpus.Count} GNU character-class observations verified in the C locale." );
}

static async Task VerifyIntervals( string executable ) {
	using var source = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "interval-recognition.jsonl" ) );
	var corpus = GnuIntervalCorpus.Read( source );
	foreach ( var item in corpus ) {
		var observed = await Invoke( executable, [item.Syntax, item.NewlineIsAlternation ? "1" : "0", "0", item.Pattern, item.Input,
			"0", "0", "0", "0", "0", item.SuppressCaptures ? "1" : "0", "-", "-", "1", item.RecognizeIntervals ? "1" : "0"] );
		int[][]? spans = observed == "compile-error" ? null : observed == "no-match" ? [] : observed.Split( ';' )
			.Select( span => span.Split( ',' ).Select( value => Int32.Parse( value, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
		if ( ( item.Expected is null ) != ( spans is null ) ||
			( item.Expected is not null && spans is not null && !PosixAnchorCorpus.SameSpans( item.Expected, spans ) ) ) {
			throw new InvalidOperationException( $"GNU interval result changed for {item.Id}: {observed}. Review before changing expectations." );
		}
		Console.WriteLine( $"{item.Id} GNU interval result verified." );
	}
	Console.WriteLine( $"{corpus.Count}/{corpus.Count} GNU interval observations verified in the C locale." );
}

static async Task VerifyPlusQuestion( string executable ) {
	using var source = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "plus-question-mark.jsonl" ) );
	var corpus = GnuPlusQuestionCorpus.Read( source );
	foreach ( var item in corpus ) {
		var observed = await Invoke( executable, [item.Syntax, item.NewlineIsAlternation ? "1" : "0", "0", item.Pattern, item.Input,
			"0", "0", item.LimitedOperators ? "1" : "0", "0", "0", item.SuppressCaptures ? "1" : "0", "-", "-", "1", "1", item.BackslashPlusQuestionMark is null ? "-" : item.BackslashPlusQuestionMark.Value ? "1" : "0"] );
		int[][]? spans = observed == "compile-error" ? null : observed == "no-match" ? [] : observed.Split( ';' )
			.Select( span => span.Split( ',' ).Select( value => Int32.Parse( value, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
		if ( ( item.Expected is null ) != ( spans is null ) ||
			( item.Expected is not null && spans is not null && !PosixAnchorCorpus.SameSpans( item.Expected, spans ) ) ) {
			throw new InvalidOperationException( $"GNU plus/question-mark result changed for {item.Id}: {observed}. Review before changing expectations." );
		}
		Console.WriteLine( $"{item.Id} GNU plus/question-mark result verified." );
	}
	Console.WriteLine( $"{corpus.Count}/{corpus.Count} GNU plus/question-mark observations verified in the C locale." );
}

static async Task VerifyIntervalBraces( string executable ) {
	using var source = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "interval-braces.jsonl" ) );
	var corpus = GnuIntervalBraceCorpus.Read( source );
	foreach ( var item in corpus ) {
		var observed = await Invoke( executable, [item.Syntax, item.NewlineIsAlternation ? "1" : "0", "0", item.Pattern, item.Input,
			"0", "0", "0", "0", "0", item.SuppressCaptures ? "1" : "0", "-", "-", "1", item.RecognizeIntervals ? "1" : "0", "-", item.BareIntervalBraces is null ? "-" : item.BareIntervalBraces.Value ? "1" : "0"] );
		int[][]? spans = observed == "compile-error" ? null : observed == "no-match" ? [] : observed.Split( ';' )
			.Select( span => span.Split( ',' ).Select( value => Int32.Parse( value, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
		if ( ( item.Expected is null ) != ( spans is null ) ||
			( item.Expected is not null && spans is not null && !PosixAnchorCorpus.SameSpans( item.Expected, spans ) ) ) {
			throw new InvalidOperationException( $"GNU interval-brace result changed for {item.Id}: {observed}. Review before changing expectations." );
		}
		Console.WriteLine( $"{item.Id} GNU interval-brace result verified." );
	}
	Console.WriteLine( $"{corpus.Count}/{corpus.Count} GNU interval-brace observations verified in the C locale." );
}

static async Task VerifyGroupParentheses( string executable ) {
	using var source = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "group-parentheses.jsonl" ) );
	var corpus = GnuGroupParenthesisCorpus.Read( source );
	foreach ( var item in corpus ) {
		var observed = await Invoke( executable, [item.Syntax, item.NewlineIsAlternation ? "1" : "0", "0", item.Pattern, item.Input,
			"0", "0", "0", "0", "0", item.SuppressCaptures ? "1" : "0", "-", "-", "1", "1", "-", "-", item.BareGroupParentheses is null ? "-" : item.BareGroupParentheses.Value ? "1" : "0"] );
		int[][]? spans = observed == "compile-error" ? null : observed == "no-match" ? [] : observed.Split( ';' )
			.Select( span => span.Split( ',' ).Select( value => Int32.Parse( value, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
		if ( ( item.Expected is null ) != ( spans is null ) ||
			( item.Expected is not null && spans is not null && !PosixAnchorCorpus.SameSpans( item.Expected, spans ) ) ) {
			throw new InvalidOperationException( $"GNU group-parenthesis result changed for {item.Id}: {observed}. Review before changing expectations." );
		}
		Console.WriteLine( $"{item.Id} GNU group-parenthesis result verified." );
	}
	Console.WriteLine( $"{corpus.Count}/{corpus.Count} GNU group-parenthesis observations verified in the C locale." );
}

static async Task VerifyAlternationBars( string executable ) {
	using var source = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "alternation-bars.jsonl" ) );
	var corpus = GnuAlternationBarCorpus.Read( source );
	foreach ( var item in corpus ) {
		var observed = await Invoke( executable, [item.Syntax, item.NewlineIsAlternation ? "1" : "0", "0", item.Pattern, item.Input,
			"0", "0", item.LimitedOperators ? "1" : "0", "0", "0", "0", "-", "-", "1", "1", "-", "-", "-", item.BareAlternationBar is null ? "-" : item.BareAlternationBar.Value ? "1" : "0"] );
		if ( observed == "compile-error" ) { throw new InvalidOperationException( $"GNU oracle rejected {item.Id}." ); }
		int[][] spans = observed == "no-match" ? [] : observed.Split( ';' )
			.Select( span => span.Split( ',' ).Select( value => Int32.Parse( value, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
		if ( !PosixAnchorCorpus.SameSpans( item.Expected, spans ) ) {
			throw new InvalidOperationException( $"GNU alternation-bar result changed for {item.Id}: {observed}. Review before changing expectations." );
		}
		Console.WriteLine( $"{item.Id} GNU alternation-bar result verified." );
	}
	Console.WriteLine( $"{corpus.Count}/{corpus.Count} GNU alternation-bar observations verified in the C locale." );
}

static async Task VerifyUnmatchedParentheses( string executable ) {
	using var source = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "unmatched-parentheses.jsonl" ) );
	var corpus = GnuUnmatchedParenthesisCorpus.Read( source );
	foreach ( var item in corpus ) {
		var observed = await Invoke( executable, [item.Syntax, item.NewlineIsAlternation ? "1" : "0", "0", item.Pattern, item.Input,
			"0", "0", "0", "0", "0", item.SuppressCaptures ? "1" : "0", "-", "-", "1", "1", "-", "-", item.BareGroupParentheses is null ? "-" : item.BareGroupParentheses.Value ? "1" : "0", "-", item.UnmatchedRightParenIsLiteral is null ? "-" : item.UnmatchedRightParenIsLiteral.Value ? "1" : "0"] );
		int[][]? spans = observed == "compile-error" ? null : observed == "no-match" ? [] : observed.Split( ';' )
			.Select( span => span.Split( ',' ).Select( value => Int32.Parse( value, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
		if ( ( item.Expected is null ) != ( spans is null ) ||
			( item.Expected is not null && spans is not null && !PosixAnchorCorpus.SameSpans( item.Expected, spans ) ) ) {
			throw new InvalidOperationException( $"GNU unmatched-parenthesis result changed for {item.Id}: {observed}. Review before changing expectations." );
		}
		Console.WriteLine( $"{item.Id} GNU unmatched-parenthesis result verified." );
	}
	Console.WriteLine( $"{corpus.Count}/{corpus.Count} GNU unmatched-parenthesis observations verified in the C locale." );
}

static async Task VerifyInvalidIntervals( string executable ) {
	using var source = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "invalid-intervals.jsonl" ) );
	var corpus = GnuInvalidIntervalCorpus.Read( source );
	foreach ( var item in corpus ) {
		var observed = await Invoke( executable, [item.Syntax, "0", "0", item.Pattern, item.Input,
			"0", "0", "0", item.DisableBackReferences ? "1" : "0", "0", item.SuppressCaptures ? "1" : "0", "-", "-", "1", "1", "-", item.BareIntervalBraces ? "1" : "0", "-", "-", "-", item.InvalidIntervalIsOrdinary ? "1" : "0"] );
		int[][]? spans = observed == "compile-error" ? null : observed == "no-match" ? [] : observed.Split( ';' )
			.Select( span => span.Split( ',' ).Select( value => Int32.Parse( value, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
		if ( ( item.Expected is null ) != ( spans is null ) ||
			( item.Expected is not null && spans is not null && !PosixAnchorCorpus.SameSpans( item.Expected, spans ) ) ) {
			throw new InvalidOperationException( $"GNU invalid-interval result changed for {item.Id}: {observed}. Review before changing expectations." );
		}
		Console.WriteLine( $"{item.Id} GNU invalid-interval result verified." );
	}
	Console.WriteLine( $"{corpus.Count}/{corpus.Count} GNU invalid-interval observations verified in the C locale." );
}

static async Task VerifyRepetitionContexts( string executable ) {
	using var source = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "repetition-contexts.jsonl" ) );
	var corpus = GnuRepetitionContextCorpus.Read( source );
	foreach ( var item in corpus ) {
		var observed = await Invoke( executable, [item.Syntax, item.NewlineIsAlternation ? "1" : "0", "0", item.Pattern, item.Input,
			"0", item.ContextIndependentAnchors ? "1" : "0", item.LimitedOperators ? "1" : "0", item.DisableBackReferences ? "1" : "0", "0", item.SuppressCaptures ? "1" : "0", "-", "-", "1", item.RecognizeIntervals ? "1" : "0", item.BareOperatorSpelling ? "0" : "1", item.BareOperatorSpelling ? "1" : "0", item.BareOperatorSpelling ? "1" : "0", item.BareOperatorSpelling ? "1" : "0", "-", item.InvalidIntervalIsOrdinary ? "1" : "0", item.ContextIndependentOperators ? "1" : "0", item.RejectLeadingOperators ? "1" : "0", item.RejectInvalidDuplicate ? "1" : "0"] );
		int[][]? spans = observed == "compile-error" ? null : observed == "no-match" ? [] : observed.Split( ';' )
			.Select( span => span.Split( ',' ).Select( value => Int32.Parse( value, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
		if ( ( item.Expected is null ) != ( spans is null ) ||
			( item.Expected is not null && spans is not null && !PosixAnchorCorpus.SameSpans( item.Expected, spans ) ) ) {
			throw new InvalidOperationException( $"GNU repetition-context result changed for {item.Id}: {observed}. Review before changing expectations." );
		}
		Console.WriteLine( $"{item.Id} GNU repetition-context result verified." );
	}
	Console.WriteLine( $"{corpus.Count}/{corpus.Count} GNU repetition-context observations verified in the C locale." );
}

static async Task VerifyProfileCaptures( string executable ) {
	var observations = 0;
	var searches = 0;
	var repeated = 0;
	foreach ( var name in GnuProfileCaptureCases.ReferenceProfiles ) {
		var profile = GnuProfileCaptureCases.Profile( name );
		foreach ( var (pattern, input, expected) in GnuProfileCaptureCases.RepeatedSpans( profile ) ) {
			var native = await Invoke( executable, [name, "0", "0", "0", Hex( pattern ), Hex( input )] );
			Check( $"{name}/{pattern} on '{input}' native", Read( native ), expected );
			Check( $"{name}/{pattern} on '{input}' managed", Spans( Compile( pattern, profile ), input ), expected );
			repeated++;
		}
		var cases = profile.LimitedOperators ? GnuProfileCaptureCases.All : GnuProfileCaptureCases.All.Concat( GnuProfileCaptureCases.Alternatives );
		foreach ( var item in cases ) {
			foreach ( var suppress in new[] { false, true } ) {
				var options = profile with { IgnoreCase = item.IgnoreCase, SuppressCaptures = suppress };
				var pattern = item.Pattern( options );
				var native = await Invoke( executable, [name, "0", item.IgnoreCase ? "1" : "0", suppress ? "1" : "0", Hex( pattern ), Hex( item.Input ), item.Start.ToString( CultureInfo.InvariantCulture ), item.AtStart ? "1" : "0"] );
				Check( $"{name}/{item.Id} native (RE_NO_SUB={suppress})", Read( native ), suppress ? item.NativeSuppressed : item.Native );
				var expression = Compile( pattern, options );
				var search = new RegularExpressionMatchOptions { StartIndex = item.Start, RequireMatchAtStart = item.AtStart };
				Check( $"{name}/{item.Id} managed (SuppressCaptures={suppress})", Spans( expression, item.Input, search ), suppress ? item.Managed.Take( 1 ).ToArray() : item.Managed );
				observations++;
			}
		}
		foreach ( var pattern in GnuProfileCaptureCases.SearchPatterns( profile ) ) {
			var expression = Compile( pattern, profile );
			foreach ( var input in BinarySubjects( 5 ) ) {
				var output = await Invoke( executable, [name, "0", "0", "0", Hex( pattern ), Hex( input ), "--all-starts"] );
				var lines = output.Split( '\n', StringSplitOptions.TrimEntries );
				if ( lines.Length != 2 * ( input.Length + 1 ) ) { throw new InvalidDataException( $"Missing {name} search results for {pattern}." ); }
				var index = 0;
				for ( var start = 0; start <= input.Length; start++ ) {
					foreach ( var exact in new[] { false, true } ) {
						var search = new RegularExpressionMatchOptions { StartIndex = start, RequireMatchAtStart = exact };
						Check( $"{name}/{pattern} on '{input}' at {start} (exact={exact})", Spans( expression, input, search ), Read( lines[index++] ) );
						searches++;
					}
				}
			}
		}
		Console.WriteLine( $"{name} repeated-capture fixtures and bounded searches verified." );
	}
	foreach ( var item in GnuProfileCaptureCases.Literals ) {
		foreach ( var suppress in new[] { false, true } ) {
			var options = GnuProfileCaptureCases.Profile( item.Profile ) with { SuppressCaptures = suppress };
			var expected = suppress ? item.Expected.Take( 1 ).ToArray() : item.Expected;
			var output = await Invoke( executable, [item.Profile, "0", "0", suppress ? "1" : "0", Hex( item.Pattern ), Hex( item.Input )] );
			Check( $"{item.Id} native (RE_NO_SUB={suppress})", Read( output ), expected );
			Check( $"{item.Id} managed (SuppressCaptures={suppress})", Spans( Compile( item.Pattern, options ), item.Input ), expected );
			observations++;
		}
	}
	Console.WriteLine( $"{observations}/{observations} cross-profile raw GNU capture observations verified against separate managed expectations, including literal-syntax controls." );
	Console.WriteLine( $"{searches}/{searches} GNU interval/backreference searches verified across eleven reference-enabled profiles at every offset through binary subject length five." );
	Console.WriteLine( $"{repeated}/{repeated} repeated-group span and register checks verified across eleven reference-enabled profiles." );

	// Keep register reporting enabled. RE_NO_SUB changes native acceptance for some
	// empty references. Only explicitly listed incomplete native pairs use a
	// separate managed contract. All other registers must match exactly.
	var subjects = BinarySubjects( 6 ).ToArray();
	var encoded = String.Join( ",", subjects.Select( Hex ) );
	var incomplete = GnuIncompleteRegisterCases.All
		.SelectMany( item => item.Inputs.Select( input => (item, input) ) )
		.ToDictionary( row => (row.item.Pattern, row.input), row => row.item );
	if ( incomplete.Count != 542 ) { throw new InvalidDataException( "Changed GNU incomplete-register inventory." ); }
	await CheckRepeatedSpans( "audit", ["*", "+", "?", "{2}", "{1,2}", "{2,3}", "{2,}"], 122_682 );
	if ( incomplete.Count != 0 ) { throw new InvalidDataException( "Unused GNU incomplete-register fixtures." ); }
	await CheckRepeatedSpans( "wider intervals", ["{0,2}", "{0,3}", "{1,3}", "{2,4}"], 70_104 );

	async Task CheckRepeatedSpans( string name, string[] repetitions, int expected ) {
		var comparisons = 0;
		var separate = 0;
		foreach ( var pattern in RepeatedPatterns( repetitions ) ) {
			var expression = Compile( pattern, GnuRegexProfiles.PosixExtended );
			var output = await Invoke( executable, ["PosixExtended", "0", "0", "0", Hex( pattern ), encoded, "--subjects"] );
			var lines = output.Split( '\n', StringSplitOptions.TrimEntries );
			if ( lines.Length != subjects.Length ) { throw new InvalidDataException( $"Missing GNU repeated-group results for {pattern}." ); }
			for ( var i = 0; i < subjects.Length; i++ ) {
				var managed = Spans( expression, subjects[i] );
				var native = Read( lines[i] );
				var id = $"PosixExtended/{pattern} on '{subjects[i]}'";
				if ( incomplete.Remove( (pattern, subjects[i]), out var fixture ) ) {
					Check( $"{id} native", native, fixture.Native );
					Check( $"{id} managed", managed, fixture.Managed );
					Check( $"{id} whole", [managed[0]], [native[0]] );
					separate++;
				} else {
					Check( id, managed, native );
				}
				comparisons++;
			}
		}
		if ( comparisons != expected ) { throw new InvalidDataException( $"Expected {expected} GNU {name} searches, observed {comparisons}." ); }
		Console.WriteLine( $"{comparisons}/{expected} GNU PosixExtended {name} searches verified. All registers agree in {comparisons - separate}. Separate native and managed contracts verified in {separate}." );
	}

	static IEnumerable<string> RepeatedPatterns( string[] repetitions ) {
		string[] bodies = [
			"a", "a*", "a?", "a+", "a|b", "a|aa", "aa|a", "a|ab", "a(b)?", "(a)?b", "(a*)b",
			"(a|b)", "a(b*)", "(ab|a)", "(a|aa)", "(a|b)*", "(a)(b)", "(a|ab)b?", "(a*)", "(a?)(b?)", "a*b?"
		];
		string[] suffixes = ["", "b", "a*", @"\1", @"b\1", @"\1b", @"\2"];
		foreach ( var body in bodies ) {
			foreach ( var repetition in repetitions ) {
				foreach ( var suffix in suffixes ) {
					if ( suffix == @"\2" && !body.Contains( '(' ) ) { continue; }
					yield return $"({body}){repetition}{suffix}";
				}
			}
		}
	}

	static string Hex( string value ) => Convert.ToHexStringLower( Encoding.ASCII.GetBytes( value ) );
	static int[][] Read( string output ) => output == "no-match" ? [] : output.Split( ';' ).Select( pair => pair.Split( ',' ).Select( value => Int32.Parse( value, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
	static void Check( string id, int[][] observed, int[][] expected ) {
		if ( !PosixAnchorCorpus.SameSpans( expected, observed ) ) {
			throw new InvalidOperationException( $"GNU profile capture disagreement for {id}. Expected {System.Text.Json.JsonSerializer.Serialize( expected )}, observed {System.Text.Json.JsonSerializer.Serialize( observed )}." );
		}
	}
	static ICompiledRegularExpression Compile( string pattern, GnuRegexOptions options ) {
		var result = GnuRegularExpressionProvider.Default.Compile( pattern, options );
		return result.Expression ?? throw new InvalidOperationException( $"Failed to compile {pattern}: {result.Diagnostic}." );
	}
	static int[][] Spans( ICompiledRegularExpression expression, string input, RegularExpressionMatchOptions? options = null ) {
		var result = expression.Match( input, options );
		if ( !result.IsSuccess ) { throw new InvalidOperationException( $"Managed search failed: {result.Diagnostic}." ); }
		return result.Match is not { } match ? [] : [
			[match.Index, match.Index + match.Length],
			..match.Captures.Select( capture => capture.Success ? new[] { capture.Index, capture.Index + capture.Length } : [-1, -1] )
		];
	}
}

static async Task VerifyCanonicalProfiles( string executable ) {
	using var definitions = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "canonical-profiles.json" ) );
	var manifest = GnuCanonicalProfileManifest.Read( definitions );
	var description = await Invoke( executable, ["--describe"] );
	var observed = new Dictionary<string, ulong>( StringComparer.Ordinal );
	foreach ( var line in description.Split( '\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries ) ) {
		var fields = line.Split( ' ', StringSplitOptions.RemoveEmptyEntries );
		if ( fields.Length != 2 || !UInt64.TryParse( fields[1], NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var mask ) || !observed.TryAdd( fields[0], mask ) ) {
			throw new InvalidDataException( "Malformed native GNU profile inventory." );
		}
	}
	if ( observed.Count != manifest.Profiles.Length || manifest.Profiles.Any( item => !observed.TryGetValue( item.Name, out var mask ) || mask != item.NumericMask ) ) {
		throw new InvalidOperationException( "Pinned GNU profile macro compositions changed. Review the source before changing expectations." );
	}
	Console.WriteLine( $"{manifest.Profiles.Length}/{manifest.Profiles.Length} pinned GNU profile compositions verified." );
	using var source = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "canonical-profile-cases.jsonl" ) );
	var corpus = GnuCanonicalProfileCorpus.Read( source );
	foreach ( var item in corpus ) {
		await Verify( item.Id, item.Profile, item.Pattern, item.Input, item.NewlineAnchors, item.IgnoreCase, item.SuppressCaptures, item.Expected );
	}
	Console.WriteLine( $"{corpus.Count}/{corpus.Count} GNU canonical-profile observations verified in the C locale." );
	foreach ( var item in GnuRepeatedCaptureCases.All.Concat( GnuRepeatedCaptureCases.Searches ).Concat( GnuRepeatedCaptureCases.Composed ) ) {
		await Verify( item.Id, item.Profile, item.Pattern, item.Input, false, item.IgnoreCase, false, item.Expected, start: item.Start, atStart: item.AtStart );
		await Verify( item.Id, item.Profile, item.Pattern, item.Input, false, item.IgnoreCase, true, item.NativeSuppressed ?? item.Whole, start: item.Start, atStart: item.AtStart );
	}
	Console.WriteLine( $"Verified {GnuRepeatedCaptureCases.All.Length} repeated-capture, {GnuRepeatedCaptureCases.Searches.Length} search and {GnuRepeatedCaptureCases.Composed.Length} composed interval cases with and without native RE_NO_SUB." );
	// Complete-span fixtures keep raw Gnulib registers separate from both managed contracts.
	foreach ( var item in GnuCompleteSpanCases.All ) {
		await Verify( item.Id, "PosixBasic", item.Pattern, item.Input, false, item.IgnoreCase, false, item.Native, start: item.Start, atStart: item.AtStart );
		await Verify( item.Id, "PosixBasic", item.Pattern, item.Input, false, item.IgnoreCase, true, item.NativeSuppressed, start: item.Start, atStart: item.AtStart );
		foreach ( var suppress in new[] { false, true } ) {
			var posix = Icod.Expressions.Bre.Provider.Default.Compile( item.Pattern, new Icod.Expressions.Posix.PosixRegularExpressionOptions { IgnoreCase = item.IgnoreCase, SuppressCaptures = suppress } );
			var gnu = GnuRegularExpressionProvider.Default.Compile( item.Pattern, GnuRegexProfiles.PosixBasic with { IgnoreCase = item.IgnoreCase, SuppressCaptures = suppress } );
			if ( !posix.IsSuccess || !gnu.IsSuccess ) { throw new InvalidOperationException( $"Complete-span fixture {item.Id} failed to compile." ); }
			var search = new RegularExpressionMatchOptions { StartIndex = item.Start, RequireMatchAtStart = item.AtStart };
			if ( !PosixAnchorCorpus.SameSpans( suppress ? item.Posix.Take( 1 ).ToArray() : item.Posix, ManagedSpans( posix.Expression!, item.Input, search ) ) ||
				!PosixAnchorCorpus.SameSpans( suppress ? item.Gnu.Take( 1 ).ToArray() : item.Gnu, ManagedSpans( gnu.Expression!, item.Input, search ) ) ) {
				throw new InvalidOperationException( $"Managed complete-span contract disagreement for {item.Id} (SuppressCaptures={suppress})." );
			}
		}
	}
	Console.WriteLine( $"{2 * GnuCompleteSpanCases.All.Length}/{2 * GnuCompleteSpanCases.All.Length} raw GNU complete-span observations verified against independent POSIX and managed GNU expectations." );
	var inputs = BinarySubjects( 5 ).ToArray();
	var anchoredCount = 0;
	var searchCount = 0;
	foreach ( var body in new[] { "a*", "[ab]*", @"a\?", @"a\|aa", "a*b*", @"\(ab\)*", "a" } ) {
		foreach ( var bounds in new[] { "2", "3", "2,3", "2," } ) {
			var pair = String.Concat( @"\(", body, @"\)\{", bounds, @"\}\1" );
			var anchored = Compile( String.Concat( "^", pair, "$" ) );
			foreach ( var input in inputs ) {
				await Verify( $"{anchored.Pattern} on '{input}'", "PosixBasic", anchored.Pattern, input, false, false, false, ManagedSpans( anchored, input ), verbose: false );
				anchoredCount++;
			}
			if ( bounds.Contains( ',' ) ) {
				var expression = Compile( pair );
				foreach ( var input in inputs ) { searchCount += await VerifySearchStarts( expression, input ); }
			}
		}
	}
	Console.WriteLine( $"Verified {anchoredCount} anchored interval/backreference whole matches and capture arrays against the native GNU PosixBasic profile." );
	Console.WriteLine( $"Verified {searchCount} variable-interval search and exact-start results at every offset against the native GNU PosixBasic profile." );
	var singleReference = Compile( GnuRepeatedCaptureCases.RunSearch );
	var singleSearches = 0;
	foreach ( var input in BinarySubjects( 10 ).Where( input => input.Length >= 6 ) ) {
		singleSearches += await VerifySearchStarts( singleReference, input );
	}
	Console.WriteLine( $"Verified {singleSearches} longer forward and exact-start searches with one interval backreference against the native GNU PosixBasic profile." );
	var suffixSearches = 0;
	foreach ( var suffix in new[] { "a*", "a*$", "b*", "b*$", "[ab]*", ".*", @"b\{0,3\}", @"b\?", "b*x", "a*b*$" } ) {
		var expression = Compile( GnuRepeatedCaptureCases.RunSearch + suffix );
		foreach ( var input in inputs ) { suffixSearches += await VerifySearchStarts( expression, input ); }
	}
	var longerSuffixSearches = 0;
	foreach ( var suffix in new[] { "b*", "b*$" } ) {
		var expression = Compile( GnuRepeatedCaptureCases.RunSearch + suffix );
		foreach ( var input in BinarySubjects( 10 ).Where( input => input.Length >= 6 ) ) {
			longerSuffixSearches += await VerifySearchStarts( expression, input );
		}
	}
	Console.WriteLine( $"Verified {suffixSearches} variable-suffix searches through length five and {longerSuffixSearches} longer forward and exact-start searches against the native GNU PosixBasic profile." );
	var separatedSearches = 0;
	foreach ( var suffix in new[] { @"a*\1", @"a*\1$", @"b*\1", @"b*\1$", @"a\?\1$", @"a\{0,3\}\1$", @"a*\1b*\1$", @"a*\1z$" } ) {
		var expression = Compile( GnuRepeatedCaptureCases.RunSearch + suffix );
		foreach ( var input in inputs ) { separatedSearches += await VerifySearchStarts( expression, input ); }
	}
	Console.WriteLine( $"Verified {separatedSearches} separated-reference searches through length five against the native GNU PosixBasic profile." );
	var longerSeparatedSearches = 0;
	foreach ( var suffix in new[] { @"a*\1", @"a*\1$" } ) {
		var expression = Compile( GnuRepeatedCaptureCases.RunSearch + suffix );
		foreach ( var input in BinarySubjects( 10 ).Where( input => input.Length >= 6 ) ) {
			longerSeparatedSearches += await VerifySearchStarts( expression, input );
		}
	}
	Console.WriteLine( $"Verified {longerSeparatedSearches} longer separated-reference forward and exact-start searches against the native GNU PosixBasic profile." );
	var alternatingSearches = 0;
	foreach ( var body in new[] { @"a*\|b*", @"b*\|a*", @"a*\|ab*", @"ab*\|a*", @"a\|b*", @"a*\|b", @"a*\|[ab]*" } ) {
		foreach ( var references in new[] { @"\1", @"\1\1" } ) {
			var expression = Compile( String.Concat( @"\(", body, @"\)\{2,\}", references ) );
			foreach ( var input in inputs ) { alternatingSearches += await VerifySearchStarts( expression, input ); }
		}
	}
	var longerAlternatingSearches = 0;
	foreach ( var suffix in new[] { "", @"\1" } ) {
		var expression = Compile( GnuRepeatedCaptureCases.AlternatingSearch + suffix );
		foreach ( var input in BinarySubjects( 10 ).Where( input => input.Length >= 6 ) ) {
			longerAlternatingSearches += await VerifySearchStarts( expression, input );
		}
	}
	Console.WriteLine( $"Verified {alternatingSearches} alternating-group searches through length five and {longerAlternatingSearches} longer forward and exact-start searches against the native GNU PosixBasic profile." );
	var laterGroupSearches = 0;
	foreach ( var suffix in new[] { @"\1\(b\)\2", @"\1\(b\)\2$", @"\1\(b\)$", @"\(b\)\2", @"\(b\)\2$", @"\1\(b\)\2\1$" } ) {
		var expression = Compile( GnuRepeatedCaptureCases.RunSearch + suffix );
		foreach ( var input in inputs ) { laterGroupSearches += await VerifySearchStarts( expression, input ); }
	}
	var longerLaterGroupSearches = 0;
	foreach ( var suffix in new[] { @"\1\(b\)\2", @"\1\(b\)\2$" } ) {
		var expression = Compile( GnuRepeatedCaptureCases.RunSearch + suffix );
		foreach ( var input in BinarySubjects( 10 ).Where( input => input.Length >= 6 ) ) {
			longerLaterGroupSearches += await VerifySearchStarts( expression, input );
		}
	}
	Console.WriteLine( $"Verified {laterGroupSearches} later-group searches through length five and {longerLaterGroupSearches} longer forward and exact-start searches against the native GNU PosixBasic profile." );
	var composedCount = 0;
	foreach ( var pattern in GnuRepeatedCaptureCases.ComposedPatterns ) {
		var expression = Compile( pattern );
		foreach ( var input in inputs ) { composedCount += await VerifySearchStarts( expression, input ); }
	}
	Console.WriteLine( $"Verified {composedCount} composed interval/backreference search and exact-start results at every offset against the native GNU PosixBasic profile." );
	var longerControls = 0;
	var consecutiveSearches = 0;
	foreach ( var pattern in GnuRepeatedCaptureCases.ComposedPatterns ) {
		var expression = Compile( pattern );
		var consecutive = GnuRepeatedCaptureCases.ConsecutiveRunReferences.Contains( pattern );
		foreach ( var input in BinarySubjects( consecutive ? 9 : 7 ).Where( input => input.Length >= 6 ) ) {
			if ( consecutive ) {
				consecutiveSearches += await VerifySearchStarts( expression, input );
			} else {
				await Verify( $"{pattern} on '{input}'", "PosixBasic", pattern, input, false, false, false, ManagedSpans( expression, input ), verbose: false );
				longerControls++;
			}
		}
	}
	Console.WriteLine( $"Verified {longerControls} longer composed controls and {consecutiveSearches} forward and exact-start searches with consecutive references against the native GNU PosixBasic profile." );

	async Task<int> VerifySearchStarts( ICompiledRegularExpression expression, string input ) {
		var output = await Invoke( executable, ["PosixBasic", "0", "0", "0", Hex( expression.Pattern ), Hex( input ), "--all-starts"] );
		var lines = output.Split( '\n', StringSplitOptions.TrimEntries );
		if ( lines.Length != 2 * ( input.Length + 1 ) ) { throw new InvalidDataException( $"Missing GNU search results for {expression.Pattern} on '{input}'." ); }
		var index = 0;
		for ( var start = 0; start <= input.Length; start++ ) {
			foreach ( var atStart in new[] { false, true } ) {
				var options = new RegularExpressionMatchOptions { StartIndex = start, RequireMatchAtStart = atStart };
				Compare( $"{expression.Pattern} on '{input}' at {start} (exact={atStart})", lines[index++], ManagedSpans( expression, input, options ) );
			}
		}
		return index;
	}

	async Task Verify( string id, string profile, string pattern, string input, bool newline, bool ignoreCase, bool suppress, int[][]? expected, bool verbose = true, int start = 0, bool atStart = false ) {
		string[] arguments = [profile, newline ? "1" : "0", ignoreCase ? "1" : "0", suppress ? "1" : "0", Hex( pattern ), Hex( input )];
		if ( start != 0 || atStart ) { arguments = [..arguments, start.ToString( CultureInfo.InvariantCulture ), atStart ? "1" : "0"]; }
		Compare( $"{id} (RE_NO_SUB={suppress})", await Invoke( executable, arguments ), expected );
		if ( verbose ) { Console.WriteLine( $"{id} native GNU profile result verified." ); }
	}

	static string Hex( string value ) => Convert.ToHexStringLower( Encoding.ASCII.GetBytes( value ) );

	static ICompiledRegularExpression Compile( string pattern ) {
		var result = GnuRegularExpressionProvider.Default.Compile( pattern, GnuRegexProfiles.PosixBasic );
		return result.Expression ?? throw new InvalidOperationException( $"Failed to compile {pattern}: {result.Diagnostic}." );
	}

	static int[][] ManagedSpans( ICompiledRegularExpression expression, string input, RegularExpressionMatchOptions? options = null ) {
		var result = expression.Match( input, options );
		if ( !result.IsSuccess ) { throw new InvalidOperationException( $"Managed match failed for {expression.Pattern} on '{input}': {result.Diagnostic}." ); }
		return result.Match is not { } match ? [] : [
			[match.Index, match.Index + match.Length],
			..match.Captures.Select( c => c.Success ? new[] { c.Index, c.Index + c.Length } : [-1, -1] )
		];
	}

	static void Compare( string id, string output, int[][]? expected ) {
		int[][]? spans = output == "compile-error" ? null : output == "no-match" ? [] : output.Split( ';' )
			.Select( span => span.Split( ',' ).Select( value => Int32.Parse( value, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
		if ( ( expected is null ) != ( spans is null ) || ( expected is not null && spans is not null && !PosixAnchorCorpus.SameSpans( expected, spans ) ) ) {
			throw new InvalidOperationException( $"GNU profile disagreement for {id}. Expected {System.Text.Json.JsonSerializer.Serialize( expected )}, native returned {output}." );
		}
	}
}

static IEnumerable<string> BinarySubjects( int maximumLength ) {
	for ( var length = 0; length <= maximumLength; length++ ) {
		for ( var bits = 0; bits < 1 << length; bits++ ) {
			var subject = new char[length];
			for ( var index = 0; index < length; index++ ) {
				subject[index] = ( bits & ( 1 << index ) ) == 0 ? 'a' : 'b';
			}
			yield return new string( subject );
		}
	}
}

static async Task<string> Invoke( string executable, string[] arguments ) {
	var start = new ProcessStartInfo( executable ) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
	foreach ( var argument in arguments ) { start.ArgumentList.Add( argument ); }
	using var process = Process.Start( start ) ?? throw new InvalidOperationException( "Could not start GNU oracle." );
	var output = process.StandardOutput.ReadToEndAsync();
	var error = process.StandardError.ReadToEndAsync();
	await process.WaitForExitAsync();
	var observed = ( await output ).Trim();
	var diagnostic = await error;
	if ( process.ExitCode != 0 ) { throw new InvalidOperationException( $"GNU oracle failed: {process.ExitCode}, {observed}, {diagnostic}." ); }
	return observed;
}
