using System.Globalization;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Internal.Text;
using Strict = Icod.Expressions.Internal.Posix;

namespace Icod.Expressions.Internal.Matching;

/// <summary>Searches a decoded subject with the nodes and character policy selected at compile time.</summary>
internal sealed class CompiledExpression : ICompiledRegularExpression, IPreparedCompiledRegularExpression {
	private readonly RegexNode expression;
	private readonly RegularExpressionOptions options;
	private readonly IRegularExpressionCharacterClassProvider classes;
	private readonly LiteralPrefix? prefix;
	private readonly SearchConstraints constraints;

	internal CompiledExpression(
		string pattern, RegexNode expression, int captureCount,
		RegularExpressionOptions options, IRegularExpressionCharacterClassProvider classes, SearchConstraints constraints
	) {
		Pattern = pattern;
		CaptureCount = captureCount;
		this.expression = expression;
		this.options = options;
		this.classes = classes;
		this.constraints = constraints;
		if ( constraints.Start is null && !constraints.SuffixIsWhole ) {
			prefix = LiteralPrefix.Create( pattern, captureCount, options, classes );
		}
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
		cancellationToken.ThrowIfCancellationRequested();
		return MatchDecoded( DecodedInput.Decode( input, cancellationToken ), options ?? new(), cancellationToken );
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
		inputOptions ??= new();
		if ( !Enum.IsDefined( inputOptions.DecodingMode ) || !Enum.IsDefined( inputOptions.InvalidEncodingPolicy ) ) {
			throw new ArgumentOutOfRangeException( nameof( inputOptions ) );
		}
		cancellationToken.ThrowIfCancellationRequested();
		var decoded = DecodedInput.Decode( input, inputOptions, cancellationToken );
		return MatchDecoded( decoded, matchOptions ?? new(), copyBytes: false, cancellationToken );
	}

	/// <inheritdoc/>
	public ValueTask<RegularExpressionByteMatchResult> MatchAsync(
		ReadOnlyMemory<byte> input,
		RegularExpressionInputOptions? inputOptions = null,
		RegularExpressionByteMatchOptions? matchOptions = null,
		CancellationToken cancellationToken = default
	) => ValueTask.FromResult( Match( input, inputOptions, matchOptions, cancellationToken ) );

	/// <inheritdoc/>
	public RegularExpressionMatchResult MatchPrepared(
		PreparedInput input,
		RegularExpressionMatchOptions? options = null,
		CancellationToken cancellationToken = default
	) {
		ArgumentNullException.ThrowIfNull( input );
		if ( !input.IsText ) {
			throw new ArgumentException( "Prepared input does not contain a .NET string source.", nameof( input ) );
		}
		return MatchDecoded( input.Decoded, options ?? new(), cancellationToken );
	}

	/// <inheritdoc/>
	public RegularExpressionByteMatchResult MatchPrepared(
		PreparedInput input,
		RegularExpressionByteMatchOptions? options = null,
		CancellationToken cancellationToken = default
	) {
		ArgumentNullException.ThrowIfNull( input );
		if ( input.IsText ) {
			throw new ArgumentException( "Prepared input does not contain an authoritative byte source.", nameof( input ) );
		}
		return MatchDecoded( input.Decoded, options ?? new(), copyBytes: true, cancellationToken );
	}

	private RegularExpressionMatchResult MatchDecoded(
		DecodedInput input, RegularExpressionMatchOptions options, CancellationToken cancellationToken
	) {
		cancellationToken.ThrowIfCancellationRequested();
		if ( !input.TryGetUnitIndex( options.StartIndex, out var start ) ) {
			return RegularExpressionMatchResult.Failed( new(
				RegularExpressionDiagnosticCode.InvalidStartIndex,
				"start index is outside the input or splits a surrogate pair"
			) );
		}
		return Search( input, start, options.RequireMatchAtStart, options.NotBeginningOfLine, options.NotEndOfLine, cancellationToken )
			.ToText( input, cancellationToken );
	}

	private RegularExpressionByteMatchResult MatchDecoded(
		DecodedInput input, RegularExpressionByteMatchOptions options, bool copyBytes, CancellationToken cancellationToken
	) {
		cancellationToken.ThrowIfCancellationRequested();
		if ( !input.TryGetUnitIndex( options.StartByteOffset, out var start ) ) {
			return RegularExpressionByteMatchResult.Failed( new(
				RegularExpressionDiagnosticCode.InvalidStartByteOffset,
				"start byte offset is outside the input or splits a decoded UTF-8 unit"
			) );
		}
		return Search( input, start, options.RequireMatchAtStart, options.NotBeginningOfLine, options.NotEndOfLine, cancellationToken )
			.ToBytes( input, copyBytes, cancellationToken );
	}

	private SearchResult Search(
		DecodedInput input, int firstStart, bool requireMatchAtStart,
		bool notBeginningOfLine, bool notEndOfLine, CancellationToken cancellationToken
	) {
		if ( !requireMatchAtStart ) {
			if ( ( constraints.Start is not null && firstStart != 0 ) ||
				( constraints.Start == RegexAssertionKind.BeginLine && notBeginningOfLine ) ||
				( constraints.End == RegexAssertionKind.EndLine && notEndOfLine ) ) {
				return default;
			}
			if ( constraints.Suffix is { } suffix ) {
				var position = input.Length - suffix.Length;
				if ( position < firstStart || ( constraints.SuffixIsWhole && constraints.Start is not null && position != 0 ) ) {
					return default;
				}
				if ( !LiteralPrefix.MatchesAt( input, position, suffix, classes, options.IgnoreCase, cancellationToken ) ) {
					return default;
				}
				// When the suffix is the entire body, it fixes the start.
				// The matcher still determines participation and capture positions.
				if ( constraints.SuffixIsWhole ) { return SearchStarts( position, position ); }
			}
			if ( constraints.Literal is { } literal && !literal.IsPresent( input, firstStart, cancellationToken ) ) {
				return default;
			}
		}
		if ( prefix is null || ( requireMatchAtStart && !prefix.IsComplete ) ) {
			return SearchStarts( firstStart, requireMatchAtStart || constraints.Start is not null ? firstStart : input.Length );
		}

		// Work in decoded units throughout retries. A complete literal has no captures or assertions.
		var next = firstStart;
		while ( true ) {
			var candidate = prefix.Find( input, next, requireMatchAtStart, cancellationToken );
			if ( candidate < 0 ) {
				return default;
			}
			if ( prefix.IsComplete ) {
				return new( new RegexCaptureSpan( candidate, candidate + prefix.Length ) );
			}
			var result = SearchStarts( candidate, candidate );
			if ( result.Whole is not null || result.Diagnostic is not null ) {
				return result;
			}
			next = candidate + 1;
		}

		// Finite budgets use one context for the entire search. Prefix retries retain fresh contexts.
		SearchResult SearchStarts( int first, int last ) {
			var context = new RegexMatchContext( input, options, classes, notBeginningOfLine, notEndOfLine, cancellationToken );
			var bracket = requireMatchAtStart ? null : constraints.LeadingBracket;
			try {
				for ( var start = first; start <= last; start++ ) {
					cancellationToken.ThrowIfCancellationRequested();
					if ( bracket is not null && !bracket.MatchesAt( context, start ) ) { continue; }
					context.BeginAttempt( start );
					var initial = new RegexMatchState( start, CaptureCount );
					var best = Strict.CaptureSelection.Select( expression.Match( context, initial ), context );
					if ( best is not null ) {
						// Suppression hides the result but must charge the same register walk.
						var captures = best.ReportedCaptures;
						return new( new RegexCaptureSpan( start, best.Position ), options.SuppressCaptures ? null : captures );
					}
					// Exact-start and mandatory-prefix attempts never need this retry decision.
					if ( start < last && context.CompletesThroughInitialReference( expression, initial ) ) { break; }
				}
				return default;
			} catch ( RegexMatchResourceLimitException ) {
				return new( null, Diagnostic: new(
					RegularExpressionDiagnosticCode.MatchResourceLimitExceeded,
					string.Concat(
						"regular-expression match exceeded the configured limit of ",
						options.MaximumMatchStates.ToString( CultureInfo.InvariantCulture ),
						" states"
					)
				) );
			}
		}
	}
}
