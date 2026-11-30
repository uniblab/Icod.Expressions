using System.Globalization;
using System.Text;
using Icod.Expressions.Pcre;

namespace Icod.Expressions.PackageSmoke;

internal sealed record PcreRegexPartialSmokeCase( int Id, int Profile, int Mode, string Pattern, string Subject,
	string Expected, int Flags = 0, int Start = 0, bool EndAnchored = false );

internal static class PcreRegexPartialSmoke {
	internal static IReadOnlyList<PcreRegexPartialSmokeCase> All { get; } = Build();
	private static PcreRegexPartialSmokeCase[] Build() {
		var cases = new List<PcreRegexPartialSmokeCase>(); var id = 0;
		foreach ( var p in Enumerable.Range( 0, 4 ) ) {
			foreach ( var m in new[] { 1, 2 } ) {
				var soft = m == 1; var width = p < 2 ? 4 : 2;
				void Add( string pattern, string subject, string expected, int flags = 0, int start = 0, bool endAnchored = false ) => cases.Add( new( ++id, p, m, pattern, subject, expected, flags, start, endAnchored ) );
				Add( "(abc)|(ab)", "ab", soft ? "M|0:2|0:2,-,0:2" : "P|0:2|" );
				Add( "(ab)|(abc)", "ab", "M|0:2|0:2,0:2,-" );
				Add( "abc|b", "ab", soft ? "M|1:1|1:1" : "P|0:2|" );
				Add( "(a(b)c)|(ab)", "ab", soft ? "M|0:2|0:2,-,-,0:2" : "P|0:2|" );
				Add( "(a|ab)c", "ab", "P|0:2|" );
				Add( "a(bc|b)c", "abc", soft ? "M|0:3|0:3,1:1" : "P|0:3|" );
				Add( "(abc)|()", "", soft ? "M|0:0|0:0,-,0:0" : "P|0:0|" );
				Add( "|abc", "", "M|0:0|0:0" ); Add( "", "x", "M|0:0|0:0" ); Add( "abc", "", "N||" );
				Add( "abx|bcd", "ab", "P|0:2|" ); Add( "(abc)|(ab)", "ax", "N||" );
				Add( "(?<x>abc)|(?<y>ab)", "ab", soft ? "M|0:2|0:2,-,0:2" : "P|0:2|" );
				Add( "(?|(abc)|(ab))", "ab", soft ? "M|0:2|0:2,0:2" : "P|0:2|" );
				Add( "(😀X)|(😀)", "z😀", soft ? FormattableString.Invariant( $"M|1:{width}|1:{width},-,1:{width}" ) : FormattableString.Invariant( $"P|1:{width}|" ) );
				Add( "(?i:ab)c|aB", "aB", soft ? "M|0:2|0:2" : "P|0:2|" );
				Add( "(abc)|(ab)", "\nab", "X||UnsupportedMatchMode@0", flags: 4 );
				Add( "abc|b", "\nab", "X||UnsupportedMatchMode@0", flags: 4 ); Add( "abc|b", "\nab", "N||", flags: 12 );
				Add( "(*NO_JIT)abc|b", "\nab", "N||", flags: 4 ); Add( "(*NO_START_OPT)abc|b", "\nab", "N||", flags: 4 );
				Add( "(abc)|(ab)", "abc", "X||InvalidMatchOptions@0", endAnchored: true ); Add( "a(?=a)", "a", "X||UnsupportedMatchMode@0" );
				Add( "(abc)|(ab)", "zab", soft ? "M|1:2|1:2,-,1:2" : "P|1:2|", start: 1 );
			}
		}
		return cases.ToArray();
	}
	internal static string Run( PcreRegexPartialSmokeCase item ) {
		var utf = ( item.Profile & 1 ) != 0;
		if ( item.Profile < 2 ) {
			var data = Encoding.UTF8.GetBytes( item.Pattern ); var source = Enumerable.Repeat( (byte)255, data.Length + 2 ).ToArray(); data.CopyTo( source, 1 );
			var c = PcreByteCompiler.Compile( source.AsMemory( 1, data.Length ), new() { Utf8 = utf, FirstLine = ( item.Flags & 4 ) != 0, NoStartOptimize = ( item.Flags & 8 ) != 0, EndAnchored = item.EndAnchored } );
			if ( !c.IsSuccess ) { throw new InvalidOperationException( "Regex partial byte package compile failed." ); } Array.Fill( source, (byte)'x' );
			data = Encoding.UTF8.GetBytes( item.Subject ); var subject = Enumerable.Repeat( (byte)255, data.Length + 2 ).ToArray(); data.CopyTo( subject, 1 );
			var r = c.Pattern!.MatchPartial( subject.AsMemory( 1, data.Length ), (PcrePartialMode)item.Mode, startOffset: item.Start ); Array.Fill( subject, (byte)'x' );
			if ( r.Match is not null && ( r.PartialRange is not null || !ReferenceEquals( c.Pattern.CaptureInfo, r.Match.CaptureInfo ) ) || r.PartialRange is not null && ( r.Match is not null || r.Diagnostic is not null ) ) { throw new InvalidOperationException( "Invalid byte regex partial result shape." ); }
			return String.Join( "|", Kind( r.Kind ), Range( r.PartialRange ?? r.Match?.Captures[0] ), r.Diagnostic is { } d ? String.Concat( d.Code.ToString(), "@", d.ByteOffset.ToString( CultureInfo.InvariantCulture ) ) : r.Match is { } m ? String.Join( ",", m.Captures.Select( value => value is null ? "-" : Range( value ) ) ) : "" );
		}
		var chars = Enumerable.Repeat( '\udfff', item.Pattern.Length + 2 ).ToArray(); item.Pattern.CopyTo( 0, chars, 1, item.Pattern.Length );
		var compile = PcreWordSequenceCompiler.CompileSequence( chars.AsMemory( 1, item.Pattern.Length ), new() { Utf16 = utf, FirstLine = ( item.Flags & 4 ) != 0, NoStartOptimize = ( item.Flags & 8 ) != 0, Policy = new() { EndAnchored = item.EndAnchored } } );
		if ( !compile.IsSuccess ) { throw new InvalidOperationException( "Regex partial word package compile failed." ); } Array.Fill( chars, 'x' );
		chars = Enumerable.Repeat( '\udfff', item.Subject.Length + 2 ).ToArray(); item.Subject.CopyTo( 0, chars, 1, item.Subject.Length );
		var result = compile.Pattern!.MatchPartial( chars.AsMemory( 1, item.Subject.Length ), (PcrePartialMode)item.Mode, startOffset: item.Start ); Array.Fill( chars, 'x' );
		if ( result.Match is not null && ( result.PartialRange is not null || !ReferenceEquals( compile.Pattern.CaptureInfo, result.Match.CaptureInfo ) ) || result.PartialRange is not null && ( result.Match is not null || result.Diagnostic is not null ) ) { throw new InvalidOperationException( "Invalid word regex partial result shape." ); }
		return String.Join( "|", Kind( result.Kind ), Range( result.PartialRange ?? result.Match?.Captures[0] ), result.Diagnostic is { } diagnostic ? String.Concat( diagnostic.Code.ToString(), "@", diagnostic.CodeUnitOffset.ToString( CultureInfo.InvariantCulture ) ) : result.Match is { } match ? String.Join( ",", match.Captures.Select( value => value is null ? "-" : Range( value ) ) ) : "" );
	}
	private static string Kind( PcrePartialMatchKind kind ) => kind switch { PcrePartialMatchKind.Complete => "M", PcrePartialMatchKind.Partial => "P", PcrePartialMatchKind.NoMatch => "N", _ => "X" };
	private static string Range( PcreByteCapture? value ) => value is { } r ? FormattableString.Invariant( $"{r.ByteIndex}:{r.ByteLength}" ) : "";
	private static string Range( PcreWordCapture? value ) => value is { } r ? FormattableString.Invariant( $"{r.CodeUnitIndex}:{r.CodeUnitLength}" ) : "";
	internal static void VerifyCancellationAndReuse( int profile ) {
		using var cancel = new CancellationTokenSource();
		if ( profile < 2 ) {
			var p = PcreByteCompiler.Compile( "(abc)|(ab)"u8.ToArray(), new() { Utf8 = ( profile & 1 ) != 0, WorkObserver = n => { if ( n == 1 ) { cancel.Cancel(); } } } ).Pattern!;
			try { p.MatchPartial( "ab"u8.ToArray(), PcrePartialMode.Hard, cancellationToken: cancel.Token ); throw new InvalidOperationException( "Interrupted regex partial byte match completed." ); } catch ( OperationCanceledException ) { }
			try { p.MatchPartial( "ab"u8.ToArray(), PcrePartialMode.Soft, cancellationToken: cancel.Token ); throw new InvalidOperationException( "Precancelled regex partial byte match completed." ); } catch ( OperationCanceledException ) { }
			if ( p.MatchPartial( "ab"u8.ToArray(), PcrePartialMode.Soft ).Kind != PcrePartialMatchKind.Complete || p.MatchPartial( "ab"u8.ToArray(), PcrePartialMode.Hard ).Kind != PcrePartialMatchKind.Partial || p.Match( "ab"u8.ToArray() ).Match is null ) { throw new InvalidOperationException( "Regex partial byte reuse failed." ); }
		} else {
			var p = PcreWordSequenceCompiler.CompileSequence( "(abc)|(ab)".AsMemory(), new() { Utf16 = ( profile & 1 ) != 0, WorkObserver = n => { if ( n == 1 ) { cancel.Cancel(); } } } ).Pattern!;
			try { p.MatchPartial( "ab".AsMemory(), PcrePartialMode.Hard, cancellationToken: cancel.Token ); throw new InvalidOperationException( "Interrupted regex partial word match completed." ); } catch ( OperationCanceledException ) { }
			try { p.MatchPartial( "ab".AsMemory(), PcrePartialMode.Soft, cancellationToken: cancel.Token ); throw new InvalidOperationException( "Precancelled regex partial word match completed." ); } catch ( OperationCanceledException ) { }
			if ( p.MatchPartial( "ab".AsMemory(), PcrePartialMode.Soft ).Kind != PcrePartialMatchKind.Complete || p.MatchPartial( "ab".AsMemory(), PcrePartialMode.Hard ).Kind != PcrePartialMatchKind.Partial || p.Match( "ab".AsMemory() ).Match is null ) { throw new InvalidOperationException( "Regex partial word reuse failed." ); }
		}
	}
}
