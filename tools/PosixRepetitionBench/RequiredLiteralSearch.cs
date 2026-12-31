using System.Diagnostics;
using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Ere;

namespace PosixRepetitionBench;

internal static class RequiredLiteralSearch {
	internal static void Run() {
		var expression = Provider.Default.Compile( ".*ERROR" ).Expression!;
		var raw = new RegularExpressionInputOptions { DecodingMode = TextDecodingMode.Bytes };
		Console.WriteLine( "runtime,subject,units,input,trial,elapsed_us,allocated_bytes" );
		foreach ( var length in new[] { 256, 512, 1024 } ) {
			var absent = new string( 'x', length );
			var bytes = Encoding.ASCII.GetBytes( absent );
			var prepared = RegularExpressionPreparedByteInput.Prepare( bytes );
			var partial = String.Concat( Enumerable.Repeat( "ERROX", (length + 4) / 5 ) )[..length];
			var present = String.Concat( absent.AsSpan( 5 ), "ERROR" );
			Measure( "absent", length, "string", () => expression.Match( absent ) is { IsSuccess: true, IsMatch: false } );
			Measure( "absent", length, "utf8", () => expression.Match( bytes ) is { IsSuccess: true, IsMatch: false } );
			Measure( "absent", length, "raw", () => expression.Match( bytes, raw ) is { IsSuccess: true, IsMatch: false } );
			Measure( "absent", length, "prepared", () => expression.Match( prepared ) is { IsSuccess: true, IsMatch: false } );
			Measure( "partial", length, "string", () => expression.Match( partial ) is { IsSuccess: true, IsMatch: false } );
			// Batch the positive control so that the timing includes routine collections
			// on both builds, independent of how much garbage earlier misses produced.
			Measure( "present", length, "string", () => expression.Match( present ).Match is { Index: 0 } hit && hit.Length == length,
				searchesPerTrial: 64 );
		}
	}

	internal static void RunAnchored() {
		var suffix = Provider.Default.Compile( ".*ERROR$" ).Expression!;
		var digits = Provider.Default.Compile( "^[[:digit:]]+$" ).Expression!;
		Console.WriteLine( "runtime,subject,units,input,trial,elapsed_us,allocated_bytes" );
		foreach ( var length in new[] { 128, 256, 512 } ) {
			var padding = new string( 'x', length - 5 );
			var misplaced = String.Concat( "ERROR", padding );
			var hit = String.Concat( padding, "ERROR" );
			Measure( "suffix-miss", length, "string", () => suffix.Match( misplaced ) is { IsSuccess: true, IsMatch: false } );
			Measure( "suffix-hit", length, "string", () => suffix.Match( hit ).Match is { Index: 0 } match && match.Length == length, 64 );
		}

		var utf8 = RegularExpressionPreparedByteInput.Prepare( Encoding.UTF8.GetBytes( String.Concat( "ERROR", new string( 'x', 507 ) ) ) );
		Measure( "suffix-miss", 512, "prepared-utf8", () => suffix.Match( utf8 ) is { IsSuccess: true, IsMatch: false } );
		foreach ( var length in new[] { 512, 8192 } ) {
			var letters = new string( 'x', length );
			var prepared = RegularExpressionPreparedStringInput.Prepare( letters );
			var number = new string( '7', length );
			Measure( "start-miss", length, "string", () => digits.Match( letters ) is { IsSuccess: true, IsMatch: false } );
			Measure( "start-miss", length, "prepared-string", () => digits.Match( prepared ) is { IsSuccess: true, IsMatch: false } );
			Measure( "start-hit", length, "string", () => digits.Match( number ).Match is { Index: 0 } match && match.Length == length, 16 );
		}
	}

	internal static void RunLeadingBracket() {
		var digits = Provider.Default.Compile( "[[:digit:]]+" ).Expression!;
		Console.WriteLine( "runtime,subject,units,input,trial,elapsed_us,allocated_bytes" );
		foreach ( var length in new[] { 512, 8192 } ) {
			var letters = new string( 'x', length );
			var text = RegularExpressionPreparedStringInput.Prepare( letters );
			var utf8 = RegularExpressionPreparedByteInput.Prepare( Encoding.UTF8.GetBytes( letters ) );
			var late = String.Concat( letters, "123" );
			var prepared = RegularExpressionPreparedStringInput.Prepare( late );
			var immediate = RegularExpressionPreparedStringInput.Prepare( String.Concat( "123", letters ) );
			var number = new string( '7', length );
			Measure( "bracket-miss", length, "string", () => digits.Match( letters ) is { IsSuccess: true, IsMatch: false }, 8 );
			Measure( "bracket-miss", length, "prepared-string", () => digits.Match( text ) is { IsSuccess: true, IsMatch: false }, 8 );
			Measure( "bracket-miss", length, "prepared-utf8", () => digits.Match( utf8 ) is { IsSuccess: true, IsMatch: false }, 8 );
			Measure( "bracket-late", late.Length, "string", () => digits.Match( late ).Match is { Length: 3 } hit && hit.Index == length, 8 );
			Measure( "bracket-late", late.Length, "prepared-string", () => digits.Match( prepared ).Match is { Length: 3 } hit && hit.Index == length, 8 );
			Measure( "bracket-early", late.Length, "prepared-string", () => digits.Match( immediate ).Match is { Index: 0, Length: 3 }, 1024 );
			Measure( "bracket-full", length, "string", () => digits.Match( number ).Match is { Index: 0 } hit && hit.Length == length, 8 );
		}
	}

	private static void Measure( string subject, int length, string input, Func<bool> search, int searchesPerTrial = 1 ) {
		// Compile, construct inputs, prepare bytes and warm up outside the recorded calls.
		for ( var trial = 0; trial <= 5; trial++ ) {
			var before = GC.GetAllocatedBytesForCurrentThread();
			var start = Stopwatch.GetTimestamp();
			var correct = true;
			for ( var i = 0; i < searchesPerTrial; i++ ) { correct &= search(); }
			var elapsed = Stopwatch.GetElapsedTime( start );
			var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
			if ( !correct ) { throw new InvalidOperationException( $"Unexpected {subject} result on {input}." ); }
			if ( trial > 0 ) {
				Console.WriteLine( String.Join( ",", Environment.Version, subject, length, input, trial,
					Math.Round( elapsed.TotalMicroseconds / searchesPerTrial, 1 ), allocated / searchesPerTrial ) );
			}
		}
	}
}
