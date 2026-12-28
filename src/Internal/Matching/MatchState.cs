using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Internal.Text;
using Strict = Icod.Expressions.Internal.Posix;

namespace Icod.Expressions.Internal.Matching;

/// <summary>
/// Represents regex capture span.
/// </summary>
/// <param name="Start">The start value.</param>
/// <param name="End">The end value.</param>
internal readonly record struct RegexCaptureSpan( int Start, int End );

/// <summary>
/// Provides the regex match state implementation.
/// </summary>
internal sealed class RegexMatchState {
	/// <summary>
	/// Initializes a new instance of the RegexMatchState class.
	/// </summary>
	internal RegexMatchState( int position, int captureCount ) {
		Position = position;
		Captures = new RegexCaptureSpan?[ captureCount ];
	}

	private RegexMatchState( int position, RegexCaptureSpan?[] captures, Strict.CaptureTrace? trace ) {
		Position = position;
		Captures = captures;
		PosixTrace = trace;
	}

	/// <summary>
	/// Gets the position value.
	/// </summary>
	internal int Position { get; }

	/// <summary>
	/// Gets the captures value.
	/// </summary>
	internal RegexCaptureSpan?[] Captures { get; }
	internal Strict.CaptureTrace? PosixTrace { get; }
	internal RegexMatchState WithPosixTrace( Strict.CaptureTrace trace ) => new( Position, Captures, trace );
	internal RegexMatchState ClearCaptures( int first, int count ) {
		var captures = (RegexCaptureSpan?[])Captures.Clone();
		Array.Clear( captures, first, count );
		return new( Position, captures, PosixTrace );
	}

	/// <summary>
	/// Creates a copy with position.
	/// </summary>
	internal RegexMatchState WithPosition( int position ) => new( position, Captures, PosixTrace );

	/// <summary>
	/// Creates a copy with capture.
	/// </summary>
	internal RegexMatchState WithCapture( int captureNumber, RegexCaptureSpan capture ) {
		var captures = (RegexCaptureSpan?[])Captures.Clone();
		captures[ captureNumber - 1 ] = capture;
		return new( Position, captures, PosixTrace );
	}
}

/// <summary>
/// Provides the regex match state comparer implementation.
/// </summary>
internal sealed class RegexMatchStateComparer : IEqualityComparer<RegexMatchState> {
	/// <summary>
	/// Performs the new operation.
	/// </summary>
	internal static RegexMatchStateComparer Instance { get; } = new();
	internal static RegexMatchStateComparer CapturesOnly { get; } = new( false );
	private readonly bool includeTrace;

	private RegexMatchStateComparer( bool includeTrace = true ) {
		this.includeTrace = includeTrace;
	}

	/// <inheritdoc/>
	public bool Equals( RegexMatchState? left, RegexMatchState? right ) {
		if ( ReferenceEquals( left, right ) ) {
			return true;
		}
		if ( left is null || right is null ) {
			return false;
		}
		// POSIX paths with equal final registers can still have different earlier iterations.
		if ( includeTrace && !ReferenceEquals( left.PosixTrace, right.PosixTrace ) ) { return false; }
		if ( left.Position != right.Position ) {
			return false;
		}
		if ( left.Captures.Length != right.Captures.Length ) {
			return false;
		}
		for ( var index = 0; left.Captures.Length > index; index++ ) {
			if ( left.Captures[ index ] != right.Captures[ index ] ) {
				return false;
			}
		}
		return true;
	}

	/// <inheritdoc/>
	public int GetHashCode( RegexMatchState value ) {
		var hash = new HashCode();
		if ( includeTrace && value.PosixTrace is { } trace ) { hash.Add( trace ); }
		hash.Add( value.Position );
		foreach ( var capture in value.Captures ) {
			hash.Add( capture );
		}
		return hash.ToHashCode();
	}
}

/// <summary>
/// Provides the regex match context implementation.
/// </summary>
internal sealed class RegexMatchContext {
	private long stateCount;

	/// <summary>
	/// Initializes a new instance of the RegexMatchContext class.
	/// </summary>
	internal RegexMatchContext(
		DecodedInput input,
		RegularExpressionOptions options,
		IRegularExpressionCharacterClassProvider characterClassProvider,
		bool notBeginningOfLine,
		bool notEndOfLine,
		CancellationToken cancellationToken
	) {
		Input = input;
		Options = options;
		CharacterClassProvider = characterClassProvider;
		NotBeginningOfLine = notBeginningOfLine;
		NotEndOfLine = notEndOfLine;
		CancellationToken = cancellationToken;
	}

	/// <summary>
	/// Gets the input value.
	/// </summary>
	internal DecodedInput Input { get; }

	/// <summary>
	/// Gets the options value.
	/// </summary>
	internal RegularExpressionOptions Options { get; }

	/// <summary>
	/// Gets the character class provider value.
	/// </summary>
	internal IRegularExpressionCharacterClassProvider CharacterClassProvider { get; }

	internal bool NotBeginningOfLine { get; }
	internal bool NotEndOfLine { get; }

	/// <summary>
	/// Gets the cancellation token value.
	/// </summary>
	internal CancellationToken CancellationToken { get; }

	/// <summary>
	/// Performs the register state operation.
	/// </summary>
	internal void RegisterState() {
		CancellationToken.ThrowIfCancellationRequested();
		stateCount++;
		if ( Options.MaximumMatchStates < stateCount ) {
			throw new RegexMatchResourceLimitException();
		}
	}
}

/// <summary>
/// Provides the regex match resource limit exception implementation.
/// </summary>
internal sealed class RegexMatchResourceLimitException : Exception {
}
