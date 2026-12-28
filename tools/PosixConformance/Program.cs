using System.Diagnostics;
using System.Globalization;
using Icod.Expressions.Conformance;

if ( args.Length == 2 && args[0] == "--capture-results-oracle" ) {
	await VerifyCaptureResults( Path.GetFullPath( args[1] ) );
	return;
}
if ( args.Length == 2 && args[0] == "--shortest-oracle" ) {
	await VerifyShortest( Path.GetFullPath( args[1] ) );
	return;
}
if ( args.Length != 2 || args[0] != "--oracle" ) {
	throw new ArgumentException( "Expected --oracle followed by the compiled C oracle path." );
}
var oracle = Path.GetFullPath( args[1] );
Console.WriteLine( ( await Invoke( oracle, ["--version"] ) ).Trim() );
using var source = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "posix-anchors.jsonl" ) );
var corpus = PosixAnchorCorpus.Read( source );
var verified = 0;
foreach ( var item in corpus ) {
	var output = ( await Invoke( oracle, [
		item.Dialect, item.NewLineSensitive ? "1" : "0", item.Pattern, item.Input
	] ) ).Trim();
	int[][] observed = output == "no-match" ? [] : output.Split( ';' )
		.Select( span => span.Split( ',' ).Select( number => Int32.Parse( number, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
	if ( !PosixAnchorCorpus.SameSpans( item.Posix, observed ) ) {
		throw new InvalidOperationException( $"Native POSIX result differs for {item.Id}. Got {output}." );
	}
	Console.WriteLine( $"{item.Id} POSIX verified. GNU difference {( item.Deviation ?? "none" )}." );
	verified++;
}
Console.WriteLine( $"{verified}/{corpus.Count} POSIX anchor fixtures verified. {corpus.Count( c => c.Deviation is not null )} recorded GNU differences." );

using var captureSource = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "posix-captures.jsonl" ) );
var captures = PosixCaptureCorpus.Read( captureSource );
foreach ( var item in captures ) {
	var output = ( await Invoke( oracle, [item.Dialect, "0", item.Pattern, item.Input] ) ).Trim();
	// Native capture selection has known deviations. Keep those observations separate from the standard.
	VerifyGlibcCaptureSpans( item.Id, item.Glibc, output );
	Console.WriteLine( $"{item.Id} glibc observation verified. POSIX difference {( item.NativeDeviation ?? "none" )}." );
}
Console.WriteLine( $"{captures.Count}/{captures.Count} glibc capture observations verified. " +
	$"{captures.Count( c => c.NativeDeviation is null )} POSIX agreements, {captures.Count( c => c.NativeDeviation is not null )} recorded native differences." );

using var bracketSource = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "posix-brackets.jsonl" ) );
var brackets = PosixBracketCorpus.Read( bracketSource );
foreach ( var item in brackets ) {
	var output = ( await Invoke( oracle, [item.Dialect, item.NewLineSensitive ? "1" : "0",
		item.Pattern, item.Input, item.IgnoreCase ? "1" : "0"] ) ).Trim();
	int[][]? observed = output == "compile-error" ? null : output == "no-match" ? [] : output.Split( ';' )
		.Select( span => span.Split( ',' ).Select( number => Int32.Parse( number, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
	if ( !PosixBracketCorpus.SameOutcome( item.Glibc, observed ) ) {
		throw new InvalidOperationException( $"Recorded glibc bracket observation changed for {item.Id}. Got {output}. Review against POSIX before updating." );
	}
	Console.WriteLine( $"{item.Id} glibc bracket observation verified. Difference {( item.NativeDeviation ?? "none" )}." );
}
Console.WriteLine( $"{brackets.Count}/{brackets.Count} glibc bracket observations verified. " +
	$"{brackets.Count( item => item.NativeDeviation is null )} agreements, {brackets.Count( item => item.NativeDeviation is not null )} classified differences." );

using var grammarSource = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "posix-grammar.jsonl" ) );
var grammar = PosixGrammarCorpus.Read( grammarSource );
foreach ( var item in grammar ) {
	var output = ( await Invoke( oracle, [item.Dialect, item.NewLineSensitive ? "1" : "0",
		item.Pattern, item.Input, item.IgnoreCase ? "1" : "0"] ) ).Trim();
	int[][]? observed = output == "compile-error" ? null : output == "no-match" ? [] : output.Split( ';' )
		.Select( span => span.Split( ',' ).Select( number => Int32.Parse( number, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
	if ( !PosixBracketCorpus.SameOutcome( item.Glibc, observed ) ) {
		throw new InvalidOperationException( $"Recorded glibc grammar observation changed for {item.Id}. Got {output}. Review its classification before updating." );
	}
	Console.WriteLine( $"{item.Id} glibc grammar observation verified. Difference {( item.NativeDeviation ?? "none" )}." );
}
Console.WriteLine( $"{grammar.Count}/{grammar.Count} glibc grammar observations verified. " +
	$"{grammar.Count( item => item.NativeDeviation is null )} agreements, {grammar.Count( item => item.NativeDeviation is not null )} classified policy differences." );

await VerifyDiagnostics( oracle );

using var executionSource = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "posix-execution.jsonl" ) );
var execution = PosixExecutionCorpus.Read( executionSource );
foreach ( var item in execution ) {
	var flags = ( item.NotBeginningOfLine ? 1 : 0 ) | ( item.NotEndOfLine ? 2 : 0 );
	var output = ( await Invoke( oracle, [item.Dialect, item.NewLineSensitive ? "1" : "0", item.Pattern,
		item.Input, "0", flags.ToString( CultureInfo.InvariantCulture )] ) ).Trim();
	int[][] observed = output == "no-match" ? [] : output.Split( ';' )
		.Select( span => span.Split( ',' ).Select( number => Int32.Parse( number, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
	if ( !PosixAnchorCorpus.SameSpans( item.Posix, observed ) ) {
		throw new InvalidOperationException( $"Native execution result differs for {item.Id}. Got {output}. Review against POSIX before updating." );
	}
	Console.WriteLine( $"{item.Id} POSIX execution flags verified." );
}
Console.WriteLine( $"{execution.Count}/{execution.Count} POSIX execution flag fixtures verified. 0 recorded differences." );

using var caseSource = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "posix-case-folding.jsonl" ) );
var caseFolding = PosixCaseFoldingCorpus.Read( caseSource );
foreach ( var item in caseFolding ) {
	var flags = ( item.NotBeginningOfLine ? 1 : 0 ) | ( item.NotEndOfLine ? 2 : 0 );
	var output = ( await Invoke( oracle, [item.Dialect, item.NewLineSensitive ? "1" : "0", item.Pattern,
		item.Input, item.IgnoreCase ? "1" : "0", flags.ToString( CultureInfo.InvariantCulture )] ) ).Trim();
	int[][] observed = output == "no-match" ? [] : output.Split( ';' )
		.Select( span => span.Split( ',' ).Select( number => Int32.Parse( number, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
	if ( !PosixAnchorCorpus.SameSpans( item.Glibc, observed ) ) {
		throw new InvalidOperationException( $"Recorded glibc case-folding observation changed for {item.Id}. Got {output}. Review against POSIX before updating." );
	}
	Console.WriteLine( $"{item.Id} glibc case-folding observation verified. Difference {( item.NativeDeviation ?? "none" )}." );
}
Console.WriteLine( $"{caseFolding.Count}/{caseFolding.Count} glibc case-folding observations verified. " +
	$"{caseFolding.Count( item => item.NativeDeviation is null )} POSIX agreements, {caseFolding.Count( item => item.NativeDeviation is not null )} recorded native differences." );

await VerifyCUtf8( oracle );
await VerifyCUtf8Captures( oracle );

static void VerifyGlibcCaptureSpans( string id, int[][] spans, string output ) {
	var expected = spans.Length == 0
		? "no-match"
		: String.Join( ';', spans.Select( span => FormattableString.Invariant( $"{span[0]},{span[1]}" ) ) )
	;
	if ( output != expected ) {
		throw new InvalidOperationException( $"{id} expected glibc {expected}, got {output}. Review the host version and capture rules." );
	}
}

static async Task VerifyCUtf8Captures( string oracle ) {
	var cases = PosixCUtf8CaptureCorpus.Cases;
	foreach ( var item in cases ) {
		var output = ( await Invoke( oracle, ["--c-utf8", item.Dialect, "0", item.Pattern, item.Input,
			item.IgnoreCase ? "1" : "0"] ) ).Trim();
		VerifyGlibcCaptureSpans( item.Id, item.GlibcBytes, output );
		if ( item.Difference != CaptureDifference.None ) {
			Console.WriteLine( $"C.UTF-8 {item.Id} verified {item.Difference}." );
		}
	}
	var differences = cases.Count( item => item.Difference != CaptureDifference.None );
	Console.WriteLine( $"{cases.Length} C.UTF-8 native capture observations verified, {cases.Length - differences} agreements and {differences} classified differences." );
}

static async Task VerifyCUtf8( string oracle ) {
	Console.WriteLine( ( await Invoke( oracle, ["--c-utf8", "--version"] ) ).Trim() );
	var checkedCases = 0;
	var differences = 0;
	foreach ( var dialect in new[] { "BRE", "ERE" } ) {
		foreach ( var item in PosixCUtf8Corpus.Cases ) {
			var output = ( await Invoke( oracle, ["--c-utf8", dialect, "0", item.Pattern,
				item.Input, item.IgnoreCase ? "1" : "0", "0", "--diagnostic"] ) ).Trim();
			var expected = item.Glibc switch {
				NativeOutcome.Match => FormattableString.Invariant( $"0,{System.Text.Encoding.UTF8.GetByteCount( item.Input )}" ),
				NativeOutcome.NoMatch => "no-match",
				NativeOutcome.InvalidCollation => "compile-error:REG_ECOLLATE",
				NativeOutcome.InvalidClass => "compile-error:REG_ECTYPE",
				_ => throw new InvalidOperationException( item.Id )
			};
			if ( output != expected ) {
				throw new InvalidOperationException( $"C.UTF-8 {dialect} {item.Id} expected glibc {expected}, got {output}. Review the host version and classification." );
			}
			checkedCases++;
			if ( item.Difference != LocaleDifference.None ) {
				differences++;
				Console.WriteLine( $"C.UTF-8 {dialect} {item.Id} verified {item.Difference}." );
			}
		}
	}
	Console.WriteLine( $"{checkedCases} C.UTF-8 native observations verified, including {differences} classified differences." );
}

static async Task VerifyDiagnostics( string oracle ) {
	using var source = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "posix-diagnostics.jsonl" ) );
	var corpus = PosixDiagnosticCorpus.Read( source );
	foreach ( var item in corpus ) {
		var output = ( await Invoke( oracle, [item.Dialect, "0", item.Pattern, item.Input, "0", "0", "--diagnostic"] ) ).Trim();
		var failure = output.StartsWith( "compile-error:", StringComparison.Ordinal );
		var diagnostic = failure ? output["compile-error:".Length..] : null;
		int[][]? observed = failure ? null : output == "no-match" ? [] : output.Split( ';' )
			.Select( span => span.Split( ',' ).Select( number => Int32.Parse( number, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
		if ( !PosixBracketCorpus.SameOutcome( item.Glibc, observed ) || item.GlibcDiagnostic != diagnostic ) {
			throw new InvalidOperationException( $"Recorded glibc diagnostic observation changed for {item.Id}. Got {output}. Review against POSIX before updating." );
		}
		Console.WriteLine( $"{item.Id} glibc diagnostic {diagnostic ?? "success"} verified; {item.Classification}; difference {item.NativeDeviation ?? "none"}." );
	}
	Console.WriteLine( $"{corpus.Count}/{corpus.Count} glibc diagnostic observations verified. " +
		$"{corpus.Count( item => item.Glibc is null )} named compile errors; " +
		$"{corpus.Count( item => item.NativeDeviation is not null )} separately classified outcome differences." );
}

static async Task VerifyShortest( string oracle ) {
	var version = ( await Invoke( oracle, ["--version"] ) ).Trim();
	Console.WriteLine( version );
	if ( !version.StartsWith( "shortest-supported ", StringComparison.Ordinal ) ) {
		if ( OperatingSystem.IsMacOS() ) { throw new InvalidOperationException( "macOS shortest oracle support was lost." ); }
		Console.WriteLine( "Native shortest comparison unavailable on this host. Managed qualification remains required." );
		return;
	}
	using var source = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "posix-shortest.jsonl" ) );
	var corpus = PosixShortestCorpus.Read( source ).Where( item => item.NativeCheck ).ToArray();
	var differences = new List<string>();
	foreach ( var item in corpus ) {
		var output = ( await Invoke( oracle, [item.Minimal ? "1" : "0", item.Pattern, item.Input] ) ).Trim();
		int[][] observed = output == "no-match" ? [] : output.Split( ';' )
			.Select( span => span.Split( ',' ).Select( number => Int32.Parse( number, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
		if ( !PosixAnchorCorpus.SameSpans( item.NativeObservation ?? item.Posix, observed ) ) {
			differences.Add( item.Id );
			Console.WriteLine( $"Native shortest observation changed for {item.Id}. Got {output}." );
		} else {
			Console.WriteLine( $"{item.Id} native shortest observation verified. POSIX difference {( item.NativeDeviation ?? "none" )}." );
		}
	}
	if ( differences.Count > 0 ) {
		throw new InvalidOperationException( $"Review {String.Join( ", ", differences )} against POSIX before changing native observations." );
	}
	Console.WriteLine( $"{corpus.Length}/{corpus.Length} native shortest observations verified in the C locale. " +
		$"{corpus.Count( item => item.NativeDeviation is not null )} recorded differences." );
}

static async Task VerifyCaptureResults( string oracle ) {
	Console.WriteLine( ( await Invoke( oracle, ["--version"] ) ).Trim() );
	using var source = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "posix-capture-results.jsonl" ) );
	var corpus = PosixCaptureResultCorpus.Read( source );
	foreach ( var item in corpus ) {
		var output = ( await Invoke( oracle, [item.Dialect, item.NewLineSensitive ? "1" : "0", item.IgnoreCase ? "1" : "0",
			item.NotBeginningOfLine ? "1" : "0", item.NotEndOfLine ? "1" : "0", item.SuppressCaptures ? "1" : "0",
			item.Pattern, item.Input] ) ).Trim();
		int[][] observed = output == "no-match" ? [] : output.Split( ';' )
			.Select( span => span.Split( ',' ).Select( number => Int32.Parse( number, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
		var expected = OperatingSystem.IsMacOS() ? item.Macos ?? item.Posix : item.Posix;
		if ( !PosixAnchorCorpus.SameSpans( expected, observed ) ) {
			throw new InvalidOperationException( $"Native capture-result observation differs for {item.Id}. Got {output}." );
		}
		Console.WriteLine( $"{item.Id} native capture-result observation verified. POSIX difference {( OperatingSystem.IsMacOS() ? item.MacosDeviation ?? "none" : "none" )}." );
	}
	Console.WriteLine( $"{corpus.Count}/{corpus.Count} native POSIX capture-result observations verified in the C locale. " +
		$"{corpus.Count( item => item.SuppressCaptures )} REG_NOSUB searches preserved result registers and match truth; whole spans came from ordinary mirrors. " +
		$"{corpus.Count( item => OperatingSystem.IsMacOS() && item.MacosDeviation is not null )} recorded native differences." );
}

static async Task<string> Invoke( string executable, string[] arguments ) {
	var start = new ProcessStartInfo( executable ) {
		UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true
	};
	foreach ( var argument in arguments ) { start.ArgumentList.Add( argument ); }
	using var process = Process.Start( start ) ?? throw new InvalidOperationException( "Could not start the C oracle." );
	var output = process.StandardOutput.ReadToEndAsync();
	var error = process.StandardError.ReadToEndAsync();
	await process.WaitForExitAsync();
	var result = await output;
	var diagnostic = await error;
	if ( process.ExitCode != 0 ) { throw new InvalidOperationException( $"C oracle exited {process.ExitCode}. {diagnostic}" ); }
	return result;
}
