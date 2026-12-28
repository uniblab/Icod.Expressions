using Icod.Expressions.Conformance;

// Run the same independent checks as CI over every non-NUL ASCII endpoint
// and the complete bounded two-group grammar. A mismatch fails the process.
var endpoints = new string( Enumerable.Range( 1, 127 ).Select( value => (char)value ).ToArray() );
Console.WriteLine( $"POSIX C-locale qualification on .NET {Environment.Version}" );
foreach ( var fold in new[] { false, true } ) {
	foreach ( var extended in new[] { false, true } ) {
		var checks = new CLocaleChecks( extended, fold );
		var classes = checks.CheckClassesAndDot();
		var literals = checks.CheckLiterals( endpoints );
		var ranges = checks.CheckRanges( endpoints );
		if ( classes != 32_000 || literals != 243_840 || ranges != (8_128, 8_001, 2_080_768) ) {
			throw new InvalidOperationException( $"Unexpected coverage of classes and dot ({classes}), literals ({literals}) or ranges ({ranges})." );
		}
		Console.WriteLine( $"{( extended ? "ERE" : "BRE" )} IgnoreCase={fold} verified {classes} class and dot comparisons, {literals} literal, symbol and equivalence comparisons, " +
			$"{ranges.Ordered} ordered and {ranges.Reversed} reversed endpoint pairs, {ranges.Comparisons} range comparisons." );
	}
	foreach ( var lines in new[] { false, true } ) {
		var pairs = CLocaleChecks.CheckPartitions( fold, lines, exhaustive: true );
		if ( pairs != 31_104 ) {
			throw new InvalidOperationException( $"Expected 31,104 paired searches, exercised {pairs}." );
		}
		Console.WriteLine( $"IgnoreCase={fold} NewLineSensitive={lines} verified {pairs} pairs of BRE and ERE searches." );
	}
}
