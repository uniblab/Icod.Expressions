using System.Buffers;
using System.Globalization;
using System.Text;
using Icod.CommandFramework.Text;

namespace Icod.CommandFramework.RegularExpressions;

/// <summary>
/// Provides the shared managed GNU compiled regular-expression implementation.
/// </summary>
internal sealed class GnuBasicCompiledRegularExpression : ICompiledRegularExpression {
	private readonly RegexNode expression;
	private readonly RegularExpressionOptions options;
	private readonly IRegularExpressionCharacterClassProvider characterClassProvider;

	/// <summary>
	/// Initializes a new instance of the <see cref="GnuBasicCompiledRegularExpression"/> class.
	/// </summary>
	internal GnuBasicCompiledRegularExpression(
		string pattern,
		RegexNode expression,
		int captureCount,
		RegularExpressionOptions options,
		IRegularExpressionCharacterClassProvider characterClassProvider
	) {
		Pattern = pattern;
		this.expression = expression;
		CaptureCount = captureCount;
		this.options = options;
		this.characterClassProvider = characterClassProvider;
	}

	/// <inheritdoc/>
	public string Pattern { get; }

	/// <inheritdoc/>
	public int CaptureCount { get; }

	/// <inheritdoc/>
	public RegularExpressionMatchResult Match(
		string input,
		RegularExpressionMatchOptions? options = null,
		CancellationToken cancellationToken = default
	) {
		ArgumentNullException.ThrowIfNull( input );
		options ??= new RegularExpressionMatchOptions();
		cancellationToken.ThrowIfCancellationRequested();
		var decodedInput = RegexInput.Decode( input, cancellationToken );
		return MatchDecoded( decodedInput, options, cancellationToken );
	}

	/// <summary>Searches decoded string input while preserving its original source coordinates.</summary>
	internal RegularExpressionMatchResult MatchDecoded(
		RegexInput decodedInput,
		RegularExpressionMatchOptions options,
		CancellationToken cancellationToken
	) {
		cancellationToken.ThrowIfCancellationRequested();
		if ( !decodedInput.TryGetUnitIndex( options.StartIndex, out var firstStart ) ) {
			return RegularExpressionMatchResult.Failed(
				new(
					RegularExpressionDiagnosticCode.InvalidStartIndex,
					"start index is outside the input or splits a surrogate pair"
				)
			);
		}
		var search = Search(
			decodedInput,
			firstStart,
			options.RequireMatchAtStart,
			options.NotBeginningOfLine,
			options.NotEndOfLine,
			cancellationToken
		);
		if ( search.Diagnostic is RegularExpressionDiagnostic diagnostic ) {
			return RegularExpressionMatchResult.Failed( diagnostic );
		}
		return RegularExpressionMatchResult.Succeeded(
			search.State is null
				? null
				: CreatePublicTextMatch(
					decodedInput,
					search.Start,
					search.State,
					cancellationToken
				)
		);
	}

	/// <inheritdoc/>
	public ValueTask<RegularExpressionMatchResult> MatchAsync(
		string input,
		RegularExpressionMatchOptions? options = null,
		CancellationToken cancellationToken = default
	) => ValueTask.FromResult( Match( input, options, cancellationToken ) );

	/// <inheritdoc/>
	public RegularExpressionByteMatchResult Match(
		ReadOnlyMemory<byte> input,
		RegularExpressionInputOptions? inputOptions = null,
		RegularExpressionByteMatchOptions? matchOptions = null,
		CancellationToken cancellationToken = default
	) {
		inputOptions ??= new RegularExpressionInputOptions();
		matchOptions ??= new RegularExpressionByteMatchOptions();
		if ( !Enum.IsDefined( inputOptions.DecodingMode ) ) {
			throw new ArgumentOutOfRangeException( nameof( inputOptions ) );
		}
		if ( !Enum.IsDefined( inputOptions.InvalidEncodingPolicy ) ) {
			throw new ArgumentOutOfRangeException( nameof( inputOptions ) );
		}
		cancellationToken.ThrowIfCancellationRequested();
		var decodedInput = RegexInput.Decode(
			input,
			inputOptions,
			cancellationToken
		);
		return MatchDecoded( decodedInput, matchOptions, cancellationToken );
	}

	/// <summary>Searches decoded byte input while retaining slices of the authoritative source.</summary>
	internal RegularExpressionByteMatchResult MatchDecoded(
		RegexInput decodedInput,
		RegularExpressionByteMatchOptions matchOptions,
		CancellationToken cancellationToken
	) {
		cancellationToken.ThrowIfCancellationRequested();
		if ( !decodedInput.TryGetUnitIndex( matchOptions.StartByteOffset, out var firstStart ) ) {
			return RegularExpressionByteMatchResult.Failed(
				new(
					RegularExpressionDiagnosticCode.InvalidStartByteOffset,
					"start byte offset is outside the input or splits a decoded UTF-8 unit"
				)
			);
		}
		var search = Search(
			decodedInput,
			firstStart,
			matchOptions.RequireMatchAtStart,
			matchOptions.NotBeginningOfLine,
			matchOptions.NotEndOfLine,
			cancellationToken
		);
		if ( search.Diagnostic is RegularExpressionDiagnostic diagnostic ) {
			return RegularExpressionByteMatchResult.Failed( diagnostic );
		}
		return RegularExpressionByteMatchResult.Succeeded(
			search.State is null
				? null
				: CreatePublicByteMatch(
					decodedInput,
					search.Start,
					search.State,
					cancellationToken
				)
		);
	}

	/// <inheritdoc/>
	public ValueTask<RegularExpressionByteMatchResult> MatchAsync(
		ReadOnlyMemory<byte> input,
		RegularExpressionInputOptions? inputOptions = null,
		RegularExpressionByteMatchOptions? matchOptions = null,
		CancellationToken cancellationToken = default
	) => ValueTask.FromResult( Match( input, inputOptions, matchOptions, cancellationToken ) );

	private RegexSearchResult Search(
		RegexInput input,
		int firstStart,
		bool requireMatchAtStart,
		bool notBeginningOfLine,
		bool notEndOfLine,
		CancellationToken cancellationToken
	) {
		try {
			var context = new RegexMatchContext(
				input,
				this.options,
				characterClassProvider,
				notBeginningOfLine,
				notEndOfLine,
				cancellationToken
			);
			var finalStart = requireMatchAtStart ? firstStart : input.Length;
			for ( var start = firstStart; finalStart >= start; start++ ) {
				cancellationToken.ThrowIfCancellationRequested();
				var initial = new RegexMatchState( start, CaptureCount );
				var best = PosixCaptureSelection.Select( expression.Match( context, initial ), context );
				if ( best is RegexMatchState selected ) {
					return new( start, selected, null );
				}
			}
			return new( -1, null, null );
		} catch ( RegexMatchResourceLimitException ) {
			return new(
				-1,
				null,
				new(
					RegularExpressionDiagnosticCode.MatchResourceLimitExceeded,
					string.Concat(
						"regular-expression match exceeded the configured limit of ",
						this.options.MaximumMatchStates.ToString( CultureInfo.InvariantCulture ),
						" states"
					)
				)
			);
		}
	}

	private RegularExpressionMatch CreatePublicTextMatch(
		RegexInput input,
		int start,
		RegexMatchState state,
		CancellationToken cancellationToken
	) {
		cancellationToken.ThrowIfCancellationRequested();
		var source = input.TextSource!;
		var captures = this.options.SuppressCaptures
			? Array.Empty<RegularExpressionCapture>()
			: new RegularExpressionCapture[ CaptureCount ];
		for ( var captureIndex = 0; captures.Length > captureIndex; captureIndex++ ) {
			cancellationToken.ThrowIfCancellationRequested();
			var capture = state.Captures[ captureIndex ];
			if ( capture is not RegexCaptureSpan captureSpan ) {
				captures[ captureIndex ] = new( false, -1, 0, null );
				continue;
			}
			var captureStart = input.GetSourceIndex( captureSpan.Start );
			var captureEnd = input.GetSourceIndex( captureSpan.End );
			captures[ captureIndex ] = new(
				true,
				captureStart,
				captureEnd - captureStart,
				source[ captureStart..captureEnd ]
			);
		}
		var matchStart = input.GetSourceIndex( start );
		var matchEnd = input.GetSourceIndex( state.Position );
		return new(
			matchStart,
			matchEnd - matchStart,
			source[ matchStart..matchEnd ],
			captures
		);
	}

	private RegularExpressionByteMatch CreatePublicByteMatch(
		RegexInput input,
		int start,
		RegexMatchState state,
		CancellationToken cancellationToken
	) {
		cancellationToken.ThrowIfCancellationRequested();
		var source = input.ByteSource;
		var captures = this.options.SuppressCaptures
			? Array.Empty<RegularExpressionByteCapture>()
			: new RegularExpressionByteCapture[ CaptureCount ];
		for ( var captureIndex = 0; captures.Length > captureIndex; captureIndex++ ) {
			cancellationToken.ThrowIfCancellationRequested();
			var capture = state.Captures[ captureIndex ];
			if ( capture is not RegexCaptureSpan captureSpan ) {
				captures[ captureIndex ] = new( false, -1, 0, ReadOnlyMemory<byte>.Empty );
				continue;
			}
			var captureStart = input.GetSourceIndex( captureSpan.Start );
			var captureEnd = input.GetSourceIndex( captureSpan.End );
			captures[ captureIndex ] = new(
				true,
				captureStart,
				captureEnd - captureStart,
				source.Slice( captureStart, captureEnd - captureStart )
			);
		}
		var matchStart = input.GetSourceIndex( start );
		var matchEnd = input.GetSourceIndex( state.Position );
		return new(
			matchStart,
			matchEnd - matchStart,
			source.Slice( matchStart, matchEnd - matchStart ),
			captures
		);
	}

	private readonly record struct RegexSearchResult(
		int Start,
		RegexMatchState? State,
		RegularExpressionDiagnostic? Diagnostic
	);
}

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

	private RegexMatchState( int position, RegexCaptureSpan?[] captures, PosixCaptureTrace? trace ) {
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
	internal PosixCaptureTrace? PosixTrace { get; }
	internal RegexMatchState WithPosixTrace( PosixCaptureTrace trace ) => new( Position, Captures, trace );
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
		RegexInput input,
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
	internal RegexInput Input { get; }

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
/// Provides decoded matching units and an exact mapping back to the authoritative source representation.
/// </summary>
internal sealed class RegexInput {
	private const int PreservedInvalidByteRuneBase = 0xF0000;
	private readonly Rune[] runes;
	private readonly bool[] opaqueUnits;
	private readonly int[] sourceIndices;

	private RegexInput(
		string? textSource,
		ReadOnlyMemory<byte> byteSource,
		Rune[] runes,
		bool[] opaqueUnits,
		int[] sourceIndices
	) {
		TextSource = textSource;
		ByteSource = byteSource;
		this.runes = runes;
		this.opaqueUnits = opaqueUnits;
		this.sourceIndices = sourceIndices;
	}

	/// <summary>Gets the authoritative string source for string matching.</summary>
	internal string? TextSource { get; }

	/// <summary>Gets the authoritative byte source for byte-preserving matching.</summary>
	internal ReadOnlyMemory<byte> ByteSource { get; }

	/// <summary>Gets the decoded matching-unit count.</summary>
	internal int Length => runes.Length;

	/// <summary>Gets one decoded matching unit.</summary>
	internal Rune this[ int index ] => runes[ index ];

	/// <summary>Gets whether one unit represents an opaque malformed source byte.</summary>
	internal bool IsOpaque( int index ) => opaqueUnits[ index ];

	/// <summary>Gets the source UTF-16 index or byte offset for a matching-unit boundary.</summary>
	internal int GetSourceIndex( int unitIndex ) => sourceIndices[ unitIndex ];

	/// <summary>Attempts to map an exact source boundary to a matching-unit index.</summary>
	internal bool TryGetUnitIndex( int sourceIndex, out int unitIndex ) {
		if ( 0 > sourceIndex || sourceIndices[ ^1 ] < sourceIndex ) {
			unitIndex = -1;
			return false;
		}
		var result = Array.BinarySearch( sourceIndices, sourceIndex );
		if ( 0 > result ) {
			unitIndex = -1;
			return false;
		}
		unitIndex = result;
		return true;
	}

	/// <summary>Decodes a string into Unicode-scalar matching units while retaining UTF-16 boundaries.</summary>
	internal static RegexInput Decode( string source, CancellationToken cancellationToken ) {
		var runes = new List<Rune>( source.Length );
		var indices = new List<int>( source.Length + 1 );
		var utf16Index = 0;
		while ( source.Length > utf16Index ) {
			cancellationToken.ThrowIfCancellationRequested();
			indices.Add( utf16Index );
			var status = Rune.DecodeFromUtf16(
				source.AsSpan( utf16Index ),
				out var value,
				out var consumed
			);
			if ( OperationStatus.Done != status ) {
				value = Rune.ReplacementChar;
				consumed = 1;
			}
			runes.Add( value );
			utf16Index += consumed;
		}
		indices.Add( source.Length );
		return new(
			source,
			ReadOnlyMemory<byte>.Empty,
			[ .. runes ],
			new bool[ runes.Count ],
			[ .. indices ]
		);
	}

	/// <summary>Decodes authoritative bytes according to the explicit byte/text policy.</summary>
	internal static RegexInput Decode(
		ReadOnlyMemory<byte> source,
		RegularExpressionInputOptions options,
		CancellationToken cancellationToken
	) {
		var span = source.Span;
		if ( TextDecodingMode.Bytes == options.DecodingMode ) {
			var byteRunes = new Rune[ span.Length ];
			var byteOpaqueUnits = new bool[ span.Length ];
			var byteIndices = new int[ span.Length + 1 ];
			for ( var byteInputIndex = 0; span.Length > byteInputIndex; byteInputIndex++ ) {
				cancellationToken.ThrowIfCancellationRequested();
				byteRunes[ byteInputIndex ] = new Rune( span[ byteInputIndex ] );
				byteIndices[ byteInputIndex ] = byteInputIndex;
			}
			byteIndices[ ^1 ] = span.Length;
			return new(
				null,
				source,
				byteRunes,
				byteOpaqueUnits,
				byteIndices
			);
		}

		var runes = new List<Rune>( span.Length );
		var opaqueUnits = new List<bool>( span.Length );
		var indices = new List<int>( span.Length + 1 );
		var byteIndex = 0;
		while ( span.Length > byteIndex ) {
			cancellationToken.ThrowIfCancellationRequested();
			indices.Add( byteIndex );
			var status = Rune.DecodeFromUtf8(
				span[ byteIndex.. ],
				out var value,
				out var consumed
			);
			if ( OperationStatus.Done == status ) {
				runes.Add( value );
				opaqueUnits.Add( false );
				byteIndex += consumed;
				continue;
			}
			var invalidByte = span[ byteIndex ];
			switch ( options.InvalidEncodingPolicy ) {
				case InvalidEncodingPolicy.PreserveBytes:
					runes.Add( new Rune( PreservedInvalidByteRuneBase + invalidByte ) );
					opaqueUnits.Add( true );
					byteIndex++;
					break;
				case InvalidEncodingPolicy.Replace:
					runes.Add( Rune.ReplacementChar );
					opaqueUnits.Add( false );
					byteIndex++;
					break;
				case InvalidEncodingPolicy.Throw:
					throw new DecoderFallbackException(
						string.Concat(
							"Invalid UTF-8 input at byte offset ",
							byteIndex.ToString( CultureInfo.InvariantCulture ),
							"."
						),
						[ invalidByte ],
						byteIndex
					);
				default:
					throw new InvalidOperationException( "Unknown invalid-encoding policy." );
			}
		}
		indices.Add( span.Length );
		return new( null, source, [ .. runes ], [ .. opaqueUnits ], [ .. indices ] );
	}
}

/// <summary>
/// Provides the regex match resource limit exception implementation.
/// </summary>
internal sealed class RegexMatchResourceLimitException : Exception {
}
