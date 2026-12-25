using System.Diagnostics;
using System.Globalization;
using Icod.Expressions.Conformance;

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
	int[][] observed = output == "no-match" ? [] : output.Split( ';' )
		.Select( span => span.Split( ',' ).Select( number => Int32.Parse( number, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
	// Native capture selection has known deviations. Keep those observations separate from the standard.
	if ( !PosixAnchorCorpus.SameSpans( item.Glibc, observed ) ) {
		throw new InvalidOperationException( $"Recorded glibc capture observation changed for {item.Id}. Got {output}. Review against POSIX before updating." );
	}
	Console.WriteLine( $"{item.Id} glibc observation verified. POSIX difference {( item.NativeDeviation ?? "none" )}." );
}
Console.WriteLine( $"{captures.Count}/{captures.Count} glibc capture observations verified. " +
	$"{captures.Count( c => c.NativeDeviation is null )} POSIX agreements, {captures.Count( c => c.NativeDeviation is not null )} recorded native differences." );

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
