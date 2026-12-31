using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Internal.Gnu;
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

	private RegexMatchState( int position, RegexCaptureSpan?[] captures, object? history, int unavailableReferences ) {
		Position = position;
		Captures = captures;
		History = history;
		UnavailableReferences = unavailableReferences;
	}

	/// <summary>
	/// Gets the position value.
	/// </summary>
	internal int Position { get; }

	/// <summary>
	/// Gets the captures value.
	/// </summary>
	internal RegexCaptureSpan?[] Captures { get; }
	// The compiled dialect uses either POSIX capture history or GNU interval registers.
	internal object? History { get; }
	internal IntervalRegisters? IntervalRegisters => History as IntervalRegisters;
	internal RegexCaptureSpan?[] ReportedCaptures => IntervalRegisters?.Reported ?? Captures;
	internal RegexMatchState WithIntervalRegisters( IntervalRegisters registers ) => new( Position, Captures, registers, UnavailableReferences );
	internal int UnavailableReferences { get; }
	internal RegexMatchState WithoutReferences( int mask ) => new( Position, Captures, History, UnavailableReferences | mask );
	internal Strict.CaptureTrace? PosixTrace => History as Strict.CaptureTrace;
	internal RegexMatchState WithPosixTrace( Strict.CaptureTrace trace ) => new( Position, Captures, trace, UnavailableReferences );
	internal RegexMatchState ClearCaptures( int first, int count ) {
		var captures = (RegexCaptureSpan?[])Captures.Clone();
		Array.Clear( captures, first, count );
		return new( Position, captures, History, UnavailableReferences );
	}

	/// <summary>
	/// Creates a copy with position.
	/// </summary>
	internal RegexMatchState WithPosition( int position ) => new( position, Captures, History, UnavailableReferences );

	/// <summary>
	/// Creates a copy with capture.
	/// </summary>
	internal RegexMatchState WithCapture( int captureNumber, RegexCaptureSpan capture, bool enclosing = false ) {
		var captures = (RegexCaptureSpan?[])Captures.Clone();
		captures[ captureNumber - 1 ] = capture;
		var unavailable = captureNumber <= 9 ? UnavailableReferences & ~( 1 << captureNumber ) : UnavailableReferences;
		var history = History is IntervalRegisters registers ? registers.CloseGroup( captureNumber, capture, enclosing ) : History;
		return new( Position, captures, history, unavailable );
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
		if ( left.History != right.History && ( includeTrace || left.IntervalRegisters != right.IntervalRegisters ) ) { return false; }
		if ( left.Position != right.Position || left.UnavailableReferences != right.UnavailableReferences ) {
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
		if ( value.History is { } history && ( includeTrace || history is IntervalRegisters ) ) { hash.Add( history ); }
		hash.Add( value.Position );
		hash.Add( value.UnavailableReferences );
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
	private int searchStart;
	private bool sawInitialIntervalReference;
	private bool checkingInitialReferences;

	internal void BeginAttempt( int start ) {
		searchStart = start;
		sawInitialIntervalReference = false;
	}

	internal bool TryInitialIntervalReference( int position ) {
		if ( position != searchStart ) { return false; }
		sawInitialIntervalReference = true;
		return checkingInitialReferences;
	}

	internal bool CanCrossInitialReference( int position, RegexCaptureSpan capture ) =>
		checkingInitialReferences && position == searchStart && capture.Start == position && capture.End == position;

	// A rejected register assignment stops later starts only if the entire
	// expression can finish through the empty reference at this start.
	internal bool CompletesThroughInitialReference( RegexNode expression, RegexMatchState initial ) {
		if ( !sawInitialIntervalReference ) { return false; }
		checkingInitialReferences = true;
		try {
			return expression.Match( this, initial ).Any();
		} finally {
			checkingInitialReferences = false;
		}
	}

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
	internal void RegisterState() => RegisterStates( 1 );

	internal void RegisterStates( long count ) {
		CancellationToken.ThrowIfCancellationRequested();
		stateCount += count;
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
