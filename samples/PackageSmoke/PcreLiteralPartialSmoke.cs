using System.Globalization;
using System.Text;
using Icod.Expressions.Pcre;

namespace Icod.Expressions.PackageSmoke;

internal sealed record PcreLiteralPartialSmokeCase( int Id, int Profile, int Mode, string Pattern, string Subject,
	string Expected, int Start = 0, bool Caseless = false, bool Restricted = false, bool FirstLine = false,
	bool NoStartOptimize = false, bool EndAnchored = false, bool Regex = false );

internal static class PcreLiteralPartialSmoke {
	internal static IReadOnlyList<PcreLiteralPartialSmokeCase> All { get; } = Build();
	private static PcreLiteralPartialSmokeCase[] Build() {
		var result = new List<PcreLiteralPartialSmokeCase>(); var id = 0;
		foreach ( var profile in Enumerable.Range( 0, 4 ) ) {
			foreach ( var mode in new[] { 1, 2 } ) {
				result.Add( new( ++id, profile, mode, "abc", "ab", "P|0:2|" ) );
				result.Add( new( ++id, profile, mode, "abc", "zabc", "M|1:3|" ) );
				result.Add( new( ++id, profile, mode, "abc", "ax", "N||" ) );
				result.Add( new( ++id, profile, mode, "", "x", "M|0:0|" ) );
				result.Add( new( ++id, profile, mode, "a", "", "N||" ) );
				result.Add( new( ++id, profile, mode, "a+b", "za+", "P|1:2|" ) );
				result.Add( new( ++id, profile, mode, "(*UTF)X", "(*UTF)", "P|0:6|" ) );
				result.Add( new( ++id, profile, mode, @"a\Kb", @"a\K", "P|0:3|" ) );
				result.Add( new( ++id, profile, mode, "😀X", "z😀", profile < 2 ? "P|1:4|" : "P|1:2|" ) );
				result.Add( new( ++id, profile, mode, "KX", "k", "P|0:1|", Caseless: true ) );
				result.Add( new( ++id, profile, mode, "KX", "K", "N||", Caseless: true, Restricted: true ) );
				result.Add( new( ++id, profile, mode, "abc", "\nab", "P|1:2|", FirstLine: true ) );
				result.Add( new( ++id, profile, mode, "abc", "\nab", "N||", FirstLine: true, NoStartOptimize: true ) );
				result.Add( new( ++id, profile, mode, "abc", "\nab", "P|1:2|", Start: 1, FirstLine: true, NoStartOptimize: true ) );
				result.Add( new( ++id, profile, mode, "a+b", "za+", "P|1:2|", NoStartOptimize: true ) );
				result.Add( new( ++id, profile, mode, "abc", "abc", "X||InvalidMatchOptions@0", EndAnchored: true ) );
				result.Add( new( ++id, profile, mode, "ab(?=c)", "ab", "X||UnsupportedMatchMode@0", Regex: true ) );
			}
		}
		return result.ToArray();
	}
	internal static string Run( PcreLiteralPartialSmokeCase item ) {
		var utf = ( item.Profile & 1 ) != 0;
		if ( item.Profile < 2 ) {
			var original = Encoding.UTF8.GetBytes( item.Pattern ); var source = Enumerable.Repeat( (byte)255, original.Length + 2 ).ToArray(); original.CopyTo( source, 1 );
			var c = PcreByteCompiler.Compile( source.AsMemory( 1, original.Length ), new() { Literal = !item.Regex, Utf8 = utf,
				Caseless = item.Caseless, CaselessRestricted = item.Restricted, FirstLine = item.FirstLine, NoStartOptimize = item.NoStartOptimize, EndAnchored = item.EndAnchored } );
			if ( !c.IsSuccess ) { throw new InvalidOperationException( "Partial package byte compile failed." ); }
			Array.Fill( source, (byte)'x' ); original = Encoding.UTF8.GetBytes( item.Subject ); var subject = Enumerable.Repeat( (byte)255, original.Length + 2 ).ToArray(); original.CopyTo( subject, 1 );
			var m = c.Pattern!.MatchPartial( subject.AsMemory( 1, original.Length ), (PcrePartialMode)item.Mode, startOffset: item.Start ); Array.Fill( subject, (byte)'x' );
			if ( m.Kind == PcrePartialMatchKind.Complete && ( m.PartialRange is not null || m.Match!.Captures.Count != 1 || !ReferenceEquals( c.Pattern.CaptureInfo, m.Match.CaptureInfo ) )
				|| m.Kind != PcrePartialMatchKind.Complete && m.Match is not null || m.Kind != PcrePartialMatchKind.Partial && m.PartialRange is not null ) { throw new InvalidOperationException( "Invalid byte partial result shape." ); }
			var range = m.PartialRange ?? m.Match?.Captures[0];
			return String.Join( "|", Kind( m.Kind ), range is { } value ? FormattableString.Invariant( $"{value.ByteIndex}:{value.ByteLength}" ) : "",
				m.Diagnostic is { } d ? String.Concat( d.Code.ToString(), "@", d.ByteOffset.ToString( CultureInfo.InvariantCulture ) ) : "" );
		}
		var chars = Enumerable.Repeat( '\udfff', item.Pattern.Length + 2 ).ToArray(); item.Pattern.CopyTo( 0, chars, 1, item.Pattern.Length );
		var options = new PcreWordOptions { Utf16 = utf, Caseless = item.Caseless, CaselessRestricted = item.Restricted,
			FirstLine = item.FirstLine, NoStartOptimize = item.NoStartOptimize, Policy = new() { EndAnchored = item.EndAnchored } };
		var compiled = item.Regex ? PcreWordSequenceCompiler.CompileSequence( chars.AsMemory( 1, item.Pattern.Length ), options ) : PcreWordLiteralCompiler.CompileLiteral( chars.AsMemory( 1, item.Pattern.Length ), options );
		if ( !compiled.IsSuccess ) { throw new InvalidOperationException( "Partial package word compile failed." ); } Array.Fill( chars, 'x' );
		chars = Enumerable.Repeat( '\udfff', item.Subject.Length + 2 ).ToArray(); item.Subject.CopyTo( 0, chars, 1, item.Subject.Length );
		var match = compiled.Pattern!.MatchPartial( chars.AsMemory( 1, item.Subject.Length ), (PcrePartialMode)item.Mode, startOffset: item.Start ); Array.Fill( chars, 'x' );
		if ( match.Kind == PcrePartialMatchKind.Complete && ( match.PartialRange is not null || match.Match!.Captures.Count != 1 || !ReferenceEquals( compiled.Pattern.CaptureInfo, match.Match.CaptureInfo ) )
			|| match.Kind != PcrePartialMatchKind.Complete && match.Match is not null || match.Kind != PcrePartialMatchKind.Partial && match.PartialRange is not null ) { throw new InvalidOperationException( "Invalid word partial result shape." ); }
		var wordRange = match.PartialRange ?? match.Match?.Captures[0];
		return String.Join( "|", Kind( match.Kind ), wordRange is { } capture ? FormattableString.Invariant( $"{capture.CodeUnitIndex}:{capture.CodeUnitLength}" ) : "",
			match.Diagnostic is { } diagnostic ? String.Concat( diagnostic.Code.ToString(), "@", diagnostic.CodeUnitOffset.ToString( CultureInfo.InvariantCulture ) ) : "" );
	}
	internal static void VerifyCancellationAndReuse( int profile ) {
		using var cancel = new CancellationTokenSource();
		if ( profile < 2 ) {
			var p = PcreByteCompiler.Compile( "abc"u8.ToArray(), new() { Literal = true, Utf8 = ( profile & 1 ) != 0, WorkObserver = n => { if ( n == 1 ) { cancel.Cancel(); } } } ).Pattern!;
			try { p.MatchPartial( "ab"u8.ToArray(), PcrePartialMode.Hard, cancellationToken: cancel.Token ); throw new InvalidOperationException( "Interrupted byte partial match completed." ); } catch ( OperationCanceledException ) { }
			try { p.MatchPartial( "ab"u8.ToArray(), PcrePartialMode.Soft, cancellationToken: cancel.Token ); throw new InvalidOperationException( "Precancelled byte partial match completed." ); } catch ( OperationCanceledException ) { }
			if ( p.MatchPartial( "ab"u8.ToArray(), PcrePartialMode.Soft ).Kind != PcrePartialMatchKind.Partial || p.Match( "ab"u8.ToArray() ).Match is not null || p.Match( "abc"u8.ToArray() ).Match is null ) { throw new InvalidOperationException( "Byte partial/complete reuse failed." ); }
		} else {
			var p = PcreWordLiteralCompiler.CompileLiteral( "abc".AsMemory(), new() { Utf16 = ( profile & 1 ) != 0, WorkObserver = n => { if ( n == 1 ) { cancel.Cancel(); } } } ).Pattern!;
			try { p.MatchPartial( "ab".AsMemory(), PcrePartialMode.Hard, cancellationToken: cancel.Token ); throw new InvalidOperationException( "Interrupted word partial match completed." ); } catch ( OperationCanceledException ) { }
			try { p.MatchPartial( "ab".AsMemory(), PcrePartialMode.Soft, cancellationToken: cancel.Token ); throw new InvalidOperationException( "Precancelled word partial match completed." ); } catch ( OperationCanceledException ) { }
			if ( p.MatchPartial( "ab".AsMemory(), PcrePartialMode.Hard ).Kind != PcrePartialMatchKind.Partial || p.Match( "ab".AsMemory() ).Match is not null || p.Match( "abc".AsMemory() ).Match is null ) { throw new InvalidOperationException( "Word partial/complete reuse failed." ); }
		}
	}
	private static string Kind( PcrePartialMatchKind kind ) => kind switch { PcrePartialMatchKind.Complete => "M", PcrePartialMatchKind.Partial => "P", PcrePartialMatchKind.NoMatch => "N", _ => "X" };
}
