using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Internal.Text;

namespace Icod.Expressions.Internal.Matching;

/// <summary>Match and participating captures use decoded unit boundaries until a result is returned.</summary>
internal readonly record struct SearchResult(
	RegexCaptureSpan? Whole, RegexCaptureSpan?[]? Captures = null, RegularExpressionDiagnostic? Diagnostic = null
) {
	internal RegularExpressionMatchResult ToText( DecodedInput input, CancellationToken cancellationToken ) {
		if ( Diagnostic is not null ) {
			return RegularExpressionMatchResult.Failed( Diagnostic );
		}
		if ( Whole is not { } match ) {
			return RegularExpressionMatchResult.Succeeded( null );
		}

		cancellationToken.ThrowIfCancellationRequested();
		var source = input.TextSource!;
		var captures = Captures is { Length: > 0 }
			? new RegularExpressionCapture[ Captures.Length ]
			: Array.Empty<RegularExpressionCapture>()
		;
		for ( var index = 0; index < captures.Length; index++ ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( Captures![ index ] is not { } span ) {
				captures[ index ] = new( false, -1, 0, null );
				continue;
			}
			var start = input.GetSourceIndex( span.Start );
			var end = input.GetSourceIndex( span.End );
			captures[ index ] = new( true, start, end - start, source[ start..end ] );
		}
		var matchStart = input.GetSourceIndex( match.Start );
		var matchEnd = input.GetSourceIndex( match.End );
		return RegularExpressionMatchResult.Succeeded( new(
			matchStart, matchEnd - matchStart, source[ matchStart..matchEnd ], captures
		) );
	}

	internal RegularExpressionByteMatchResult ToBytes( DecodedInput input, bool copyBytes, CancellationToken cancellationToken ) {
		if ( Diagnostic is not null ) {
			return RegularExpressionByteMatchResult.Failed( Diagnostic );
		}
		if ( Whole is not { } match ) {
			return RegularExpressionByteMatchResult.Succeeded( null );
		}

		cancellationToken.ThrowIfCancellationRequested();
		var captures = Captures is { Length: > 0 }
			? new RegularExpressionByteCapture[ Captures.Length ]
			: Array.Empty<RegularExpressionByteCapture>()
		;
		for ( var index = 0; index < captures.Length; index++ ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( Captures![ index ] is not { } span ) {
				captures[ index ] = new( false, -1, 0, ReadOnlyMemory<byte>.Empty );
				continue;
			}
			var start = input.GetSourceIndex( span.Start );
			var end = input.GetSourceIndex( span.End );
			captures[ index ] = new( true, start, end - start, Value( start, end ) );
		}
		var matchStart = input.GetSourceIndex( match.Start );
		var matchEnd = input.GetSourceIndex( match.End );
		return RegularExpressionByteMatchResult.Succeeded( new(
			matchStart, matchEnd - matchStart, Value( matchStart, matchEnd ), captures
		) );

		// Prepared matches must never expose the shared snapshot, even through a capture.
		ReadOnlyMemory<byte> Value( int start, int end ) {
			var slice = input.ByteSource[ start..end ];
			return copyBytes
				? slice.ToArray()
				: slice
			;
		}
	}
}
