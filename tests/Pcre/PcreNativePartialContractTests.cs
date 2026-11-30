using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Icod.Expressions.Pcre;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreNativePartialContractTests {
	private static readonly string ProtocolText = Resource( "PartialProtocols" );
	private static readonly IReadOnlyDictionary<string, string> Expected = ProtocolText.Split( '\n', StringSplitOptions.RemoveEmptyEntries )
		.Select( line => line.Split( '|' ) ).ToDictionary( fields => String.Join( "|", fields.Take( 6 ) ), fields => String.Join( "|", fields.Skip( 6 ) ), StringComparer.Ordinal );
	private static readonly IReadOnlyDictionary<string, PcreNativePartialQuery[]> Groups = PcreNativePartialCases.Queries()
		.GroupBy( query => String.Join( "|", query.Case.Id, query.Profile.ToString( CultureInfo.InvariantCulture ), query.Jit.ToString( CultureInfo.InvariantCulture ), query.Defaults.ToString( CultureInfo.InvariantCulture ) ) )
		.ToDictionary( group => group.Key, group => group.ToArray(), StringComparer.Ordinal );

	public static IEnumerable<object[]> Cases() => Groups.Keys.Select( key => new object[] { key } );
	[Theory]
	[MemberData( nameof( Cases ) )]
	public void BothNativeWidthsPreserveTheIndependentlyFrozenPartialProtocols( string group ) {
		foreach ( var query in Groups[group] ) {
			var actual = Run( query ); Assert.Equal( Expected[query.Key], actual.Protocol );
			if ( actual.Kind == "P" ) {
				Assert.Equal( -2, actual.Code ); Assert.Empty( actual.Captures ); Assert.DoesNotContain( ',', actual.Range );
				var span = actual.Range.Split( ':' ); var start = Int32.Parse( span[0], CultureInfo.InvariantCulture ); var length = Int32.Parse( span[1], CultureInfo.InvariantCulture );
				Assert.InRange( start, 0, query.Subject.Length ); Assert.InRange( length, 0, query.Subject.Length - start );
			}
			if ( actual.Kind is "N" or "X" or "E" ) { Assert.Empty( actual.Range ); Assert.Empty( actual.Captures ); }
		}
	}

	[Fact]
	public void InputsProtocolsOracleAndReferencePinsRequireExplicitReview() {
		using var manifest = JsonDocument.Parse( Resource( "PartialManifest" ) ); var root = manifest.RootElement;
		Assert.Equal( 1, root.GetProperty( "schema" ).GetInt32() ); Assert.Equal( "PCRE2", root.GetProperty( "engine" ).GetString() );
		Assert.Equal( "10.48", root.GetProperty( "version" ).GetString() );
		Assert.Equal( "7978954dbd2efc6f2196869290553cf1871b4ce6", root.GetProperty( "commit" ).GetString() );
		Assert.Equal( "de0259c7aaf36aa40cba8014f3fad3edde9307f9", root.GetProperty( "sljit" ).GetString() );
		Assert.Equal( "09639d45d4c03a8269fa2cde6edc7a7383bbc18c", root.GetProperty( "bridge" ).GetString() );
		Assert.Equal( root.GetProperty( "definitions" ).GetInt32(), PcreNativePartialCases.All.Count );
		var queries = PcreNativePartialCases.Queries().ToArray(); Assert.Equal( queries.Length, queries.Select( query => query.Key ).Distinct().Count() );
		Assert.Equal( root.GetProperty( "queries" ).GetInt32(), queries.Length ); Assert.Equal( queries.Length, Expected.Count );
		Assert.Equal( root.GetProperty( "inputSha256" ).GetString(), Hash( String.Concat( String.Join( "\n", queries.Select( query => query.Input ) ), "\n" ) ) );
		Assert.Equal( root.GetProperty( "protocolSha256" ).GetString(), Hash( ProtocolText ) );
		Assert.Equal( root.GetProperty( "oracleSha256" ).GetString(), Hash( Resource( "PartialOracle" ) ) );
		Assert.Equal( queries.Select( query => query.Key ).OrderBy( key => key, StringComparer.Ordinal ), Expected.Keys.OrderBy( key => key, StringComparer.Ordinal ) );
	}

	[Fact]
	public void BothPartialBitsHaveTheHardModeOutcomeAtEveryFrozenPolicy() {
		foreach ( var query in PcreNativePartialCases.Queries().Where( query => query.Partial == 3 ) ) {
			Assert.Equal( Expected[( query with { Partial = 2 } ).Key], Expected[query.Key] );
		}
	}

	[Theory]
	[InlineData( 0 )]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public void AggregateJitSizeDoesNotProveThatPartialCodeWasCompiled( int profile ) {
		var simple = PcreNativePartialCases.All.Single( item => item.Id == "literal-short" );
		var plain = Run( new( simple, profile, 0, 1, 0, 0 ) );
		var complete = Run( new( simple, profile, 1, 1, 0, 0 ) ); var all = Run( new( simple, profile, 7, 1, 0, 0 ) );
		Assert.Equal( (nuint)0, plain.JitSize ); Assert.True( complete.JitSize > 0 ); Assert.True( all.JitSize > complete.JitSize );
		Assert.Equal( plain.Protocol, complete.Protocol ); Assert.Equal( plain.Protocol, all.Protocol );
		var limited = PcreNativePartialCases.All.Single( item => item.Id == "depth-limit" );
		var fallback = Run( new( limited, profile, 1, 1, 0, 0 ) ); var partialJit = Run( new( limited, profile, 7, 1, 0, 0 ) );
		Assert.True( fallback.JitSize > 0 ); Assert.Equal( -53, fallback.Code ); Assert.Equal( "P", partialJit.Kind );
		var source = PcreNativePartialCases.All.Single( item => item.Id == "nojit-source" );
		Assert.Equal( (nuint)0, Run( new( source, profile, 7, 2, 0, 0 ) ).JitSize );
	}

	[Theory]
	[InlineData( 0 )]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public void ExistingManagedEntryPointsKeepCompleteOnlyResultsAndReuse( int profile ) {
		var utf = ( profile & 1 ) != 0; const string subject = "ab";
		var reference = PcreNative16Oracle.ExecutePartial( Units( "abc|a", profile ), Units( subject, profile ), profile, 2 ); Assert.Equal( "P", reference.Kind );
		if ( profile < 2 ) {
			var regex = PcreByteCompiler.Compile( "abc|a"u8.ToArray(), new() { Utf8 = utf } ); Assert.True( regex.IsSuccess );
			var literal = PcreByteCompiler.Compile( "abc"u8.ToArray(), new() { Utf8 = utf, Literal = true } ); Assert.True( literal.IsSuccess );
			for ( var retry = 0; retry < 3; retry++ ) { var m = regex.Pattern!.Match( "ab"u8.ToArray() ); Assert.True( m.IsSuccess ); Assert.Equal( new PcreByteCapture( 0, 1 ), m.Match!.Captures[0] ); var n = literal.Pattern!.Match( "ab"u8.ToArray() ); Assert.True( n.IsSuccess ); Assert.Null( n.Match ); }
		} else {
			var regex = PcreWordSequenceCompiler.CompileSequence( "abc|a".AsMemory(), new() { Utf16 = utf } ); Assert.True( regex.IsSuccess );
			var literal = PcreWordLiteralCompiler.CompileLiteral( "abc".AsMemory(), new() { Utf16 = utf } ); Assert.True( literal.IsSuccess );
			for ( var retry = 0; retry < 3; retry++ ) { var m = regex.Pattern!.Match( subject.AsMemory() ); Assert.True( m.IsSuccess ); Assert.Equal( new PcreWordCapture( 0, 1 ), m.Match!.Captures[0] ); var n = literal.Pattern!.Match( subject.AsMemory() ); Assert.True( n.IsSuccess ); Assert.Null( n.Match ); }
		}
	}

	[Theory]
	[InlineData( 0 )]
	[InlineData( 1 )]
	[InlineData( 2 )]
	public void CommonUtfRangesUseIndependentOriginalUnitCoordinates( int partial ) {
		foreach ( var id in new[] { "supplementary", "reset-partial", "reset-full", "unicode-mark", "assertion-reset" } ) {
			var item = PcreNativePartialCases.All.Single( row => row.Id == id ); var a = Run( new( item, 1, 7, partial, 0, 0 ) ); var b = Run( new( item, 3, 7, partial, 0, 0 ) ); Assert.Equal( a.Kind, b.Kind );
			var coordinates = new PcreDualWidthCoordinates( Encoding.UTF8.GetBytes( item.Subject ), item.Subject );
			Assert.Equal( coordinates.ByteCaptures( a.Range ), coordinates.WordCaptures( b.Range ) ); Assert.Equal( coordinates.ByteCaptures( a.Captures ), coordinates.WordCaptures( b.Captures ) );
			var mark = new string( Enumerable.Range( 0, b.Mark.Length / 4 ).Select( index => (char)UInt16.Parse( b.Mark.AsSpan( index * 4, 4 ), NumberStyles.HexNumber, CultureInfo.InvariantCulture ) ).ToArray() );
			Assert.Equal( Encoding.UTF8.GetString( Convert.FromHexString( a.Mark ) ), mark );
		}
	}

	public static IEnumerable<object[]> CancellationCases() => Enumerable.Range( 0, 4 ).SelectMany( profile => new uint[] { 0, 1, 7 }.SelectMany( jit => Enumerable.Range( 0, 3 ).Select( partial => new object[] { profile, jit, partial } ) ) );
	[Theory]
	[MemberData( nameof( CancellationCases ) )]
	public void NativeCalloutCancellationAndSubsequentQueriesStayDistinctFromPartial( int profile, uint jit, int partial ) {
		var source = Units( "(*NO_START_OPT)(a+)b", profile ); var subject = Units( "aa", profile ); var work = 0;
		var baseline = PcreNative16Oracle.ExecutePartial( source, subject, profile, partial, jit: jit, calloutObserver: step => work = step ); Assert.True( work > 0 ); Assert.Equal( partial == 0 ? "N" : "P", baseline.Kind );
		for ( var stop = 1; stop <= work; stop++ ) {
			using var cancel = new CancellationTokenSource(); var step = stop;
			Assert.Throws<OperationCanceledException>( () => PcreNative16Oracle.ExecutePartial( source, subject, profile, partial, jit: jit, cancellationToken: cancel.Token, calloutObserver: value => { if ( value == step ) { cancel.Cancel(); } } ) );
		}
		Assert.Equal( baseline.Protocol, PcreNative16Oracle.ExecutePartial( source, subject, profile, partial, jit: jit ).Protocol );
	}

	[Fact]
	public void PrecancellationAndObserverExceptionsNeverEscapeAcrossTheNativeAbi() {
		using var cancel = new CancellationTokenSource(); cancel.Cancel();
		Assert.Throws<OperationCanceledException>( () => PcreNative16Oracle.ExecutePartial( null!, null!, -1, -1, cancellationToken: cancel.Token ) );
		Assert.Throws<InvalidOperationException>( () => PcreNative16Oracle.ExecutePartial( Units( "ab", 0 ), Units( "a", 0 ), 0, 1, calloutObserver: _ => throw new InvalidOperationException( "observer" ) ) );
		Assert.Equal( "P", PcreNative16Oracle.ExecutePartial( Units( "ab", 0 ), Units( "a", 0 ), 0, 1 ).Kind );
	}

	[Theory]
	[InlineData( 0 )]
	[InlineData( 1 )]
	[InlineData( 2 )]
	[InlineData( 3 )]
	public void NativeInputCopiesAndReturnedRangesAndMarksOwnTheirStorage( int profile ) {
		var pattern = Units( "(*MARK:owned)a+b", profile ); var subject = Units( "aa", profile );
		var result = PcreNative16Oracle.ExecutePartial( pattern, subject, profile, 1, calloutObserver: _ => { Array.Fill( pattern, (ushort)'x' ); Array.Fill( subject, (ushort)'x' ); } );
		Assert.Equal( "P", result.Kind ); Assert.Equal( "0:2", result.Range ); Assert.Empty( result.Captures ); Assert.Equal( PcreNativePartialCase.Hex( "owned", profile ), result.Mark );
		Assert.Equal( "M", PcreNative16Oracle.ExecutePartial( Units( "a", profile ), Units( "a", profile ), profile, 0 ).Kind );
		Assert.Equal( "0:2", result.Range ); Assert.Equal( PcreNativePartialCase.Hex( "owned", profile ), result.Mark );
	}

	[Fact]
	public async Task NativePartialQueriesHaveNoSharedMutableMatchState() {
		var results = await Task.WhenAll( Enumerable.Range( 0, 32 ).Select( index => Task.Run( () => PcreNative16Oracle.ExecutePartial( Units( "abc|a", index % 4 ), Units( "ab", index % 4 ), index % 4, 2 ) ) ) );
		Assert.All( results, result => { Assert.Equal( "P", result.Kind ); Assert.Equal( "0:2", result.Range ); Assert.Empty( result.Captures ); } );
	}

	private static PcreNativePartialProtocol Run( PcreNativePartialQuery query ) => PcreNative16Oracle.ExecutePartial( query.Pattern, query.Subject,
		query.Profile, query.Partial, query.Case.Start( query.Profile ), query.Jit, query.Defaults, query.Mask, query.Case.Flags, query.Case.Extras,
		query.Case.Limit, query.Case.Depth, query.Case.Heap );
	private static ushort[] Units( string text, int profile ) => profile < 2 ? Encoding.UTF8.GetBytes( text ).Select( value => (ushort)value ).ToArray() : text.Select( value => (ushort)value ).ToArray();
	private static string Resource( string name ) { using var stream = typeof( PcreNativePartialContractTests ).Assembly.GetManifestResourceStream( String.Concat( "Icod.Expressions.Tests.Pcre.", name ) )!; using var reader = new StreamReader( stream, Encoding.UTF8 ); return reader.ReadToEnd(); }
	private static string Hash( string text ) => Convert.ToHexString( SHA256.HashData( Encoding.UTF8.GetBytes( text ) ) );
}
