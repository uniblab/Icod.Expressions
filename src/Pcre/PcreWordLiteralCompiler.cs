namespace Icod.Expressions.Pcre;

internal sealed record PcreWordOptions {
	public bool Utf16 { get; init; }
	public bool Ucp { get; init; }
	public bool NeverUtf { get; init; }
	public bool NeverUcp { get; init; }
	public bool NeverBackslashC { get; init; }
	public bool AltExtendedClass { get; init; }
	public bool Caseless { get; init; }
	public bool DotAll { get; init; }
	public bool Multiline { get; init; }
	public bool DollarEndOnly { get; init; }
	public bool AltCircumflex { get; init; }
	public bool FirstLine { get; init; }
	public bool NoAutoPossess { get; init; }
	public bool NoStartOptimize { get; init; }
	public bool NoDotStarAnchor { get; init; }
	public bool AltBsux { get; init; }
	public bool ExtraAltBsux { get; init; }
	public bool AltVerbNames { get; init; }
	public bool BadEscapeIsLiteral { get; init; }
	public bool AllowEmptyClass { get; init; }
	public bool PythonOctal { get; init; }
	public bool NoBackslashZero { get; init; }
	public bool EscapedCrIsLf { get; init; }
	public bool AnyCrLfNewline { get; init; }
	public bool BsrAnyCrLf { get; init; }
	public bool NoAutoCapture { get; init; }
	public bool Ungreedy { get; init; }
	public bool Extended { get; init; }
	public bool ExtendedMore { get; init; }
	public bool DuplicateNames { get; init; }
	public bool MatchUnsetBackreference { get; init; }
	public bool CaselessRestricted { get; init; }
	public bool AsciiBsD { get; init; }
	public bool AsciiBsS { get; init; }
	public bool AsciiBsW { get; init; }
	public bool AsciiPosix { get; init; }
	public bool AsciiDigit { get; init; }
	public bool AllowLookaroundBackslashK { get; init; }
	public PcreMatchPolicy Policy { get; init; }
	public int MatchWorkLimit { get; init; } = 1_000_000;
	public uint MaxPatternLength { get; init; } = 4096;
	public Action<int>? WorkObserver { get; init; }
}

internal enum PcreWordDiagnosticCode {
	InvalidWorkLimit, PatternLengthLimitExceeded, InvalidUtf16Pattern,
	InvalidUtf16Subject, InvalidStartOffset, MatchWorkLimitExceeded, InvalidSyntax, UnsupportedSyntax,
	MatchDepthLimitExceeded, InvalidMatchOptions, UnsupportedMatchMode
}

internal sealed record PcreWordDiagnostic( PcreWordDiagnosticCode Code, int CodeUnitOffset );
internal readonly record struct PcreWordCapture( int CodeUnitIndex, int CodeUnitLength );
internal sealed record PcreWordMatch( int CodeUnitIndex, int CodeUnitLength,
	IReadOnlyList<PcreWordCapture?> Captures, PcreCaptureInfo CaptureInfo ) {
	internal string MarkName { get; init; } = String.Empty;
	public PcreWordCapture? GetCapture( string name ) {
		var numbers = CaptureInfo.GetLookupGroupNumbers( name );
		for ( var index = 0; index < numbers.Count; index++ ) {
			if ( Captures[numbers[index]] is { } capture ) { return capture; }
		}
		return null;
	}
}
internal sealed record PcreWordMatchResult( PcreWordMatch? Match, PcreWordDiagnostic? Diagnostic ) {
	public bool IsSuccess => Diagnostic is null;
}
internal sealed record PcreWordCompileResult( PcreCompiledWordPattern? Pattern, PcreWordDiagnostic? Diagnostic ) {
	public bool IsSuccess => Pattern is not null && Diagnostic is null;
}

/// <summary>Compiles an explicitly literal width-16 pattern using shared literal semantics.</summary>
internal static class PcreWordLiteralCompiler {
	private const int MaximumPatternUnits = 4096;
	internal static PcreWordCompileResult CompileLiteral(
		ReadOnlyMemory<char> pattern, PcreWordOptions? options = null, CancellationToken cancellationToken = default
	) {
		cancellationToken.ThrowIfCancellationRequested();
		options ??= new();
		if ( options.MatchWorkLimit <= 0 ) { return new( null, new( PcreWordDiagnosticCode.InvalidWorkLimit, 0 ) ); }
		if ( options.DotAll || options.Multiline || options.NoAutoCapture || options.Ungreedy || options.Extended || options.ExtendedMore
			|| options.DuplicateNames || options.MatchUnsetBackreference || options.DollarEndOnly || options.AltCircumflex
			|| options.NoAutoPossess || options.NoDotStarAnchor || options.AltBsux || options.ExtraAltBsux || options.AltVerbNames
			|| options.BadEscapeIsLiteral || options.AllowEmptyClass || options.NeverUtf || options.NeverUcp || options.NeverBackslashC
			|| options.PythonOctal || options.NoBackslashZero || options.EscapedCrIsLf
			|| options.Ucp || options.AltExtendedClass || options.AllowLookaroundBackslashK
			|| options.AsciiBsD || options.AsciiBsS || options.AsciiBsW || options.AsciiPosix || options.AsciiDigit ) {
			return new( null, new( PcreWordDiagnosticCode.InvalidSyntax, 0 ) );
		}
		if ( pattern.Length > MaximumPatternUnits || (uint)pattern.Length > options.MaxPatternLength ) {
			return new( null, new( PcreWordDiagnosticCode.PatternLengthLimitExceeded, 0 ) );
		}
		var source = pattern.ToArray();
		var literals = new List<PcreByteLiteral>();
		for ( var offset = 0; offset < source.Length; ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( !PcreUtf16.TryRead( source, offset, options.Utf16, out var value, out var width ) ) {
				return new( null, new( PcreWordDiagnosticCode.InvalidUtf16Pattern, offset ) );
			}
			literals.Add( new( value ) { Caseless = options.Caseless, CaselessRestricted = options.CaselessRestricted } );
			offset += width;
		}
		cancellationToken.ThrowIfCancellationRequested();
		return new( new( [literals.ToArray()], options,
			newline: options.AnyCrLfNewline ? PcreByteNewline.AnyCrLf : PcreByteNewline.Lf, bsrAnyCrLf: options.BsrAnyCrLf,
			explicitNewline: literals.Any( literal => literal.Value is '\r' or '\n' ), literalPartial: true,
			partialPlan: new( literals.Count == 0 ) ), null );
	}
}
