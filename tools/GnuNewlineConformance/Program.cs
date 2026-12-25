using System.Diagnostics;
using System.Globalization;
using Icod.Expressions.Conformance;
using Icod.Expressions.Gnu.Conformance;

if ( args.Length != 2 || args[0] != "--oracle" ) { throw new ArgumentException( "Expected --oracle followed by the GNU oracle executable." ); }
var executable = Path.GetFullPath( args[1] );
using var source = File.OpenRead( Path.Combine( AppContext.BaseDirectory, "newline-alternation.jsonl" ) );
var corpus = GnuNewlineCorpus.Read( source );
foreach ( var item in corpus ) {
	var start = new ProcessStartInfo( executable ) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
	foreach ( var argument in new[] { item.Syntax, item.NewlineIsAlternation ? "1" : "0", item.NewLineSensitive ? "1" : "0", item.Pattern, item.Input } ) {
		start.ArgumentList.Add( argument );
	}
	using var process = Process.Start( start ) ?? throw new InvalidOperationException( "Could not start GNU oracle." );
	var output = process.StandardOutput.ReadToEndAsync();
	var error = process.StandardError.ReadToEndAsync();
	await process.WaitForExitAsync();
	var observed = ( await output ).Trim();
	var diagnostic = await error;
	if ( process.ExitCode != 0 || observed == "compile-error" ) {
		throw new InvalidOperationException( $"GNU oracle failed for {item.Id}: {process.ExitCode}, {observed}, {diagnostic}." );
	}
	int[][] spans = observed == "no-match" ? [] : observed.Split( ';' )
		.Select( span => span.Split( ',' ).Select( value => Int32.Parse( value, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
	if ( !PosixAnchorCorpus.SameSpans( item.Expected, spans ) ) {
		throw new InvalidOperationException( $"GNU newline result changed for {item.Id}: {observed}. Review before changing expectations." );
	}
	Console.WriteLine( $"{item.Id} GNU newline alternative result verified." );
}
Console.WriteLine( $"{corpus.Count}/{corpus.Count} GNU newline alternation observations verified in the C locale." );
