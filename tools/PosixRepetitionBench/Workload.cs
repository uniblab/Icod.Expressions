using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Ere;
using Icod.Expressions.Posix;
using Icod.Expressions.Internal.Posix;
using Icod.Expressions.Locales;

namespace PosixRepetitionBench;

internal enum Repetitions { Greedy, InnerShortest, OuterShortest }

internal sealed class Workload {
	private static readonly RegularExpressionByteMatchOptions AtStart = new() { RequireMatchAtStart = true };
	private readonly ICompiledRegularExpression expression;
	private readonly byte[] subject;
	private readonly RegularExpressionPreparedByteInput? prepared;
	private readonly int lastCaptureWidth;

	internal Workload( Repetitions order, string unit, int length, bool prepare ) {
		var inner = order == Repetitions.InnerShortest ? "?" : String.Empty;
		var outer = order == Repetitions.OuterShortest ? "?" : String.Empty;
		var pattern = String.Concat( "^(", unit, "{1,2}", inner, "){2,13}", outer, "b$" );
		var compiled = Provider.Default.Compile( pattern, new PosixRegularExpressionOptions {
			Locale = Locale.CUtf8, MaximumMatchStates = 4_000_000
		} );
		expression = compiled.Expression ?? throw new InvalidOperationException( compiled.Diagnostic?.Message );
		subject = Encoding.UTF8.GetBytes( String.Concat( String.Concat( Enumerable.Repeat( unit, length ) ), "b" ) );
		prepared = prepare ? RegularExpressionPreparedByteInput.Prepare( subject ) : null;
		// For 15 or 19 units, shortest children leave two units at the end.
		// Greedy children take pairs from the beginning and leave one.
		lastCaptureWidth = Encoding.UTF8.GetByteCount( unit ) * ( order == Repetitions.InnerShortest ? 2 : 1 );
	}

	internal Workload( Repetitions order, Profile profile, string pair, int length, bool prepare ) {
		var inner = order == Repetitions.InnerShortest ? "?" : String.Empty;
		var outer = order == Repetitions.OuterShortest ? "?" : String.Empty;
		var atom = String.Concat( "[", pair, "[=", pair, "=]]" );
		var pattern = String.Concat( "^(", atom, "{1,2}", inner, "){2,7}", outer, "b$" );
		var compiled = Compiler.CompileLanguageForQualification( pattern, new PosixRegularExpressionOptions {
			LocaleProfile = profile, MaximumMatchStates = 20_000_000
		}, true );
		expression = compiled.Expression ?? throw new InvalidOperationException( compiled.Diagnostic?.Message );
		var text = String.Concat( String.Concat( Enumerable.Repeat( pair, length ) ), "b" );
		subject = Encoding.UTF8.GetBytes( text );
		prepared = prepare ? RegularExpressionPreparedByteInput.Prepare( subject ) : null;
		// Enumerate group widths independently. On these two-scalar subjects,
		// a named pair can start at even positions; ordinary members anywhere.
		// Each group contains one or two atoms, and the whole span is fixed.
		var end = text.Length - 1;
		var paths = new List<int[]>();
		IEnumerable<int> Steps( int position ) {
			if ( position < end ) { yield return 1; }
			if ( position % 2 == 0 && position + 2 <= end ) { yield return 2; }
		}
		void Visit( int position, List<int> widths ) {
			if ( position == end && widths.Count >= 2 ) { paths.Add( widths.ToArray() ); }
			if ( widths.Count == 7 ) { return; }
			foreach ( var width in Steps( position ).SelectMany( first => Steps( position + first ).Prepend( 0 ).Select( second => first + second ) ).Distinct() ) {
				widths.Add( width );
				Visit( position + width, widths );
				widths.RemoveAt( widths.Count - 1 );
			}
		}
		Visit( 0, [] );
		// Compare chronological group widths. The outer shortest span is
		// fixed by the anchors and suffix, so greedy child ordering breaks ties.
		paths.Sort( ( first, second ) => {
			for ( var i = 0; i < Math.Min( first.Length, second.Length ); i++ ) {
				var value = first[i].CompareTo( second[i] );
				if ( value != 0 ) { return order == Repetitions.InnerShortest ? value : -value; }
			}
			return 0;
		} );
		lastCaptureWidth = Encoding.UTF8.GetByteCount( text.AsSpan( end - paths[0][^1], paths[0][^1] ) );
	}

	internal RegularExpressionByteMatchResult Match( CancellationToken token ) => prepared is null
		? expression.Match( subject, matchOptions: AtStart, cancellationToken: token )
		: expression.Match( prepared, AtStart, token )
	;

	internal void Verify( RegularExpressionByteMatchResult result ) {
		var match = result.Match;
		if ( !result.IsSuccess || match is null || match.ByteIndex != 0 || match.ByteLength != subject.Length ||
			!match.Value.Span.SequenceEqual( subject ) || match.Captures.Count != 1 ) {
			throw new InvalidOperationException( result.Diagnostic?.Message ?? "Unexpected whole match or capture count." );
		}
		var capture = match.Captures[0];
		var start = subject.Length - 1 - lastCaptureWidth;
		if ( !capture.Success || capture.ByteIndex != start || capture.ByteLength != lastCaptureWidth ||
			!capture.Value.Span.SequenceEqual( subject.AsSpan( start, lastCaptureWidth ) ) ) {
			throw new InvalidOperationException( "Unexpected final capture." );
		}
	}
}
