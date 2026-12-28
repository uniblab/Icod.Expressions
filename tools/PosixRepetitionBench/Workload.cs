using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Ere;
using Icod.Expressions.Posix;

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
