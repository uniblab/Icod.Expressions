using System.Globalization;
using System.Text;
using System.Text.Json;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Bre;
using Icod.Expressions.Ere;

namespace Icod.Expressions.Tests.History;

internal sealed record HistoryCase( string Id, string Dialect, string Pattern, bool Minimal, string Digest, int Budget = 0 ) {
	internal ICompiledRegularExpression Compile( int limit = Int32.MaxValue ) {
		var options = new Icod.Expressions.Posix.PosixRegularExpressionOptions { Minimal = Minimal, MaximumMatchStates = limit };
		var result = Dialect == "BRE" ? PosixBreRegularExpressionProvider.Default.Compile( Pattern, options )
			: PosixEreRegularExpressionProvider.Default.Compile( Pattern, options );
		return result.Expression ?? throw new InvalidDataException( result.Diagnostic?.Message );
	}

	internal static IEnumerable<(string Input, int Start)> Subjects() {
		for ( var length = 0; length <= 6; length++ ) {
			for ( var bits = 0; bits < 1 << length; bits++ ) {
				var input = new string( Enumerable.Range( 0, length ).Select( i => ( bits & ( 1 << i ) ) == 0 ? 'a' : 'b' ).ToArray() );
				yield return ( input, 0 );
				if ( length > 0 ) { yield return ( input, 1 ); }
			}
		}
	}

	internal static string Normalize( RegularExpressionMatchResult result ) {
		if ( !result.IsSuccess ) { return String.Concat( "error-", result.Diagnostic!.Code.ToString() ); }
		if ( result.Match is not { } match ) { return "no-match"; }
		return String.Join( ";", new[] { Span( match.Index, match.Length ) }.Concat(
			match.Captures.Select( c => c.Success ? Span( c.Index, c.Length ) : "-1,-1" ) ) );
	}

	internal static string Normalize( RegularExpressionByteMatchResult result ) {
		if ( !result.IsSuccess ) { return String.Concat( "error-", result.Diagnostic!.Code.ToString() ); }
		if ( result.Match is not { } match ) { return "no-match"; }
		return String.Join( ";", new[] { Span( match.ByteIndex, match.ByteLength ) }.Concat(
			match.Captures.Select( c => c.Success ? Span( c.ByteIndex, c.ByteLength ) : "-1,-1" ) ) );
	}

	private static string Span( int start, int length ) => String.Concat(
		start.ToString( CultureInfo.InvariantCulture ), ",", ( start + length ).ToString( CultureInfo.InvariantCulture ) );

	internal static JsonSerializerOptions JsonOptions() => new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase, WriteIndented = true };
}
