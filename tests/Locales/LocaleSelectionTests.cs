using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Internal.Locales.Collation;
using Icod.Expressions.Internal.Matching;
using Icod.Expressions.Internal.Posix;
using Icod.Expressions.Internal.Text;
using Icod.Expressions.Locales;
using Icod.Expressions.Posix;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;

namespace Icod.Expressions.Tests.Locales;

public sealed class LocaleSelectionTests {
	private const string One = "\u0cc6";
	private const string Two = "\u0cc6\u0cc2";
	private const string Three = "\u0cc6\u0cc2\u0cd5";
	private const string Atom = "[\u0cc6\u0cc2\u0cd5[." + Two + ".][." + Three + ".]]";
	private const string RangeAtom = "[\u0cc6\u0cc2\u0cd5[." + Two + ".]-[." + Two + ".][." + Three + ".]-[." + Three + ".]]";
	private static readonly string[] Members = [One, "\u0cc2", "\u0cd5", Two, Three];

	public static IEnumerable<object[]> Languages() => LocaleCollationTests.Languages();
	public static IEnumerable<object[]> Grammars() => LocaleCollationTests.Grammars();

	private static ICompiledRegularExpression Compile( string name, string pattern, bool extended = true,
		bool minimal = false, bool suppress = false, bool newline = false, int limit = int.MaxValue, bool fold = false ) {
		var result = Compiler.CompileLanguageForQualification( pattern, new PosixRegularExpressionOptions {
			LocaleProfile = Profiles.Get( name ), Minimal = minimal, SuppressCaptures = suppress,
			NewLineSensitive = newline, MaximumMatchStates = limit, IgnoreCase = fold
		}, extended );
		Assert.True( result.IsSuccess, result.Diagnostic?.Message );
		return result.Expression!;
	}

	// Independent finite literal language: no parser, collation lookup or
	// matcher histories are used to choose a partition.
	private static IEnumerable<string> Subjects() {
		yield return String.Empty;
		var level = new[] { String.Empty };
		for ( var length = 1; length <= 4; length++ ) {
			level = level.SelectMany( prefix => Members.Take( 3 ).Select( member => String.Concat( prefix, member ) ) ).ToArray();
			foreach ( var input in level ) { yield return input; }
		}
		yield return Three + Three;
		yield return "!" + Three + "!";
		yield return Three + Two + "!";
	}

	private sealed record Partition( string Text, int First, int Second, int Third ) {
		internal int Width => Text.Length;
		internal int Last => Third != 0 ? Third : Second != 0 ? Second : First;
	}

	private static Partition[] Partitions( bool nested ) {
		var blocks = nested
			? Members.Concat( Members.SelectMany( first => Members.Select( second => String.Concat( first, second ) ) ) ).Distinct().ToArray()
			: Members;
		var optional = blocks.Prepend( String.Empty );
		return (from first in blocks
			from second in optional
			from third in optional
			where second.Length != 0 || third.Length == 0
			select new Partition( String.Concat( first, second, third ), first.Length, second.Length, third.Length )).Distinct().ToArray();
	}

	private static Partition[] Rank( Partition[] choices, int order ) => (order switch {
		0 => choices.OrderByDescending( p => p.Width ).ThenByDescending( p => p.First ).ThenByDescending( p => p.Second ),
		1 => choices.OrderBy( p => p.First ).ThenBy( p => p.Second == 0 ? int.MaxValue : p.Second )
			.ThenBy( p => p.Third == 0 ? int.MaxValue : p.Third ),
		_ => choices.OrderBy( p => p.Width ).ThenByDescending( p => p.First ).ThenByDescending( p => p.Second )
	}).ToArray();

	private static int[][] Select( Partition[] ranked, string input, string suffix, int start, bool exact, bool reference ) {
		for ( var position = start; position <= (exact ? start : input.Length); position++ ) {
			foreach ( var choice in ranked ) {
				var tail = reference ? choice.Text[^choice.Last..] : suffix;
				if ( !input.AsSpan( position ).StartsWith( choice.Text, StringComparison.Ordinal ) ||
					!input.AsSpan( position + choice.Width ).StartsWith( tail, StringComparison.Ordinal ) ) { continue; }
				var end = position + choice.Width;
				return [[position, end + tail.Length], [end - choice.Last, end]];
			}
		}
		return [];
	}

	private static int[][] ByteCoordinates( string input, int[][] spans ) => spans.Select( span => span[0] < 0
		? span : span.Select( offset => Encoding.UTF8.GetByteCount( input.AsSpan( 0, offset ) ) ).ToArray() ).ToArray();

	[Theory]
	[MemberData( nameof( Languages ) )]
	public void MixedWidthPartitionsChooseCompleteSpansInBothGrammars( string name ) {
		var single = Partitions( false );
		var nested = Partitions( true );
		var subjects = Subjects().ToArray();
		var maximumWidth = subjects.Max( subject => subject.Length );
		foreach ( var (pattern, inverse, choices, order, extended, reference) in new[] {
			("(" + Atom + "){1,3}", "", single, 0, true, false),
			(@"\(" + Atom + @"\)\{1,3\}", "", single, 0, false, false),
			(@"\(" + Atom + @"\)\{1,3\}\1", "", single, 0, false, true),
			("(" + Atom + "{1,2}?){1,3}", "(" + Atom + "{1,2}){1,3}?", nested, 1, true, false),
			("(" + Atom + "{1,2}){1,3}?", "(" + Atom + "{1,2}?){1,3}", nested, 2, true, false)
		} ) {
			var ranked = Rank( choices.Where( choice => choice.Width <= maximumWidth ).ToArray(), order )
				.DistinctBy( choice => reference ? String.Concat( choice.Text, choice.Text[^choice.Last..] ) : choice.Text ).ToArray();
			foreach ( var suffix in reference ? new[] { "" } : new[] { "", "\u0cd5", "!" } ) {
				var expression = Compile( name, pattern + suffix, extended );
				var ranged = (inverse.Length == 0 ? pattern : inverse).Replace( Atom, RangeAtom, StringComparison.Ordinal );
				var bounded = Compile( name, ranged + suffix, extended, minimal: inverse.Length != 0, limit: 1_000_000 );
				var suppressed = Compile( name, pattern + suffix, extended, suppress: true );
				foreach ( var input in subjects ) {
					var bytes = Encoding.UTF8.GetBytes( input );
					var prepared = RegularExpressionPreparedByteInput.Prepare( bytes );
					var text = PreparedInput.Prepare( input );
					for ( var start = 0; start <= input.Length; start++ ) {
						foreach ( var exact in new[] { false, true } ) {
							var expected = Select( ranked, input, suffix, start, exact, reference );
							var textOptions = new RegularExpressionMatchOptions { StartIndex = start, RequireMatchAtStart = exact };
							var byteOptions = new RegularExpressionByteMatchOptions { StartByteOffset = Encoding.UTF8.GetByteCount( input.AsSpan( 0, start ) ), RequireMatchAtStart = exact };
							var byteSpans = ByteCoordinates( input, expected );
							AssertSpans( expected, TextSpans( expression.Match( input, textOptions ) ) );
							AssertSpans( expected, TextSpans( ((IPreparedCompiledRegularExpression)bounded).MatchPrepared( text, textOptions ) ) );
							AssertSpans( byteSpans, ByteSpans( expression.Match( bytes, matchOptions: byteOptions ) ) );
							AssertSpans( byteSpans, ByteSpans( bounded.Match( prepared, byteOptions ) ) );
							AssertSpans( expected.Take( 1 ).ToArray(), TextSpans( suppressed.Match( input, textOptions ) ) );
						}
					}
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( Grammars ) )]
	public async Task NestedEmptyCapturesFlagsAndOriginalCoordinates( string name, bool extended ) {
		var inner = extended ? "(" + Atom + "{0,1})" : @"\(" + Atom + @"\{0,1\}\)";
		var outer = extended ? "(" + inner + "){1,2}" : @"\(" + inner + @"\)\{1,2\}";
		var expression = Compile( name, "^" + outer + "$", extended, newline: true );
		var input = "😀\n" + Three + "\n!";
		var bytes = Encoding.UTF8.GetBytes( input );
		var prepared = RegularExpressionPreparedByteInput.Prepare( bytes );
		var textFlags = new RegularExpressionMatchOptions { StartIndex = 3, RequireMatchAtStart = true, NotBeginningOfLine = true, NotEndOfLine = true };
		var byteFlags = new RegularExpressionByteMatchOptions { StartByteOffset = 5, RequireMatchAtStart = true, NotBeginningOfLine = true, NotEndOfLine = true };
		// Longest first repetition consumes the complete three-scalar element;
		// the trailing empty repetition does not displace that capture.
		int[][] expected = [[3, 6], [3, 6], [3, 6]];
		AssertSpans( expected, TextSpans( await expression.MatchAsync( input, textFlags ) ) );
		AssertSpans( ByteCoordinates( input, expected ), ByteSpans( await expression.MatchAsync( prepared, byteFlags ) ) );
		AssertSpans( [], ByteSpans( expression.Match( prepared, byteFlags with { StartByteOffset = 8 } ) ) );
		AssertSpans( [[0, 0], [0, 0], [0, 0]], TextSpans( expression.Match( "" ) ) );
		var optional = extended ? "^(" + Atom + ")?(" + Atom + "*)$" : @"^\(" + Atom + @"\)\{0,1\}\(" + Atom + @"*\)$";
		var omitted = Compile( name, optional, extended );
		AssertSpans( [[0, 0], [-1, -1], [0, 0]], TextSpans( omitted.Match( "" ) ) );
	}

	[Theory]
	[MemberData( nameof( Languages ) )]
	public void WeightLookupPreservesAllMetadataWithoutAllocatingOnProbes( string name ) {
		var data = CollationData.ForProfile( Profiles.Get( name ) );
		var elements = data.Elements.ToArray();
		foreach ( var element in elements ) {
			Assert.True( data.TryFindWeight( element.Scalars, out var weight ) );
			Assert.Equal( element.Weight, weight );
		}
		// Warm the exact traversal, then check current-thread allocation.
		(long Allocated, bool Collected) Probe() {
			var collections = GC.CollectionCount( 0 );
			var before = GC.GetAllocatedBytesForCurrentThread();
			var sum = 0L;
			foreach ( var element in elements ) {
				if ( !data.TryFindWeight( element.Scalars, out var weight ) ) { throw new InvalidOperationException(); }
				sum += weight.Order;
			}
			var allocated = GC.GetAllocatedBytesForCurrentThread() - before;
			var collected = GC.CollectionCount( 0 ) != collections;
			Assert.True( sum > 0 );
			return (allocated, collected);
		}
		_ = Probe();
		// On .NET 8 a collection can move the counter even in a traversal
		// that only reads fields. Retry only a nonzero sample spanning a GC.
		var sample = Probe();
		for ( var retry = 0; retry < 2 && sample.Allocated != 0 && sample.Collected; retry++ ) {
			sample = Probe();
		}
		Assert.Equal( 0, sample.Allocated );
	}

	[Theory]
	[MemberData( nameof( Grammars ) )]
	public async Task ResourceFailureDoesNotReturnPartialCaptureAndPreparedInputIsReusable( string name, bool extended ) {
		var pattern = extended ? "^(" + Atom + "{1,2}){1,3}!$" : @"^\(" + Atom + @"\{1,2\}\)\{1,3\}!$";
		var input = Three + Three + "!";
		var prepared = RegularExpressionPreparedByteInput.Prepare( Encoding.UTF8.GetBytes( input ) );
		var unrestricted = Compile( name, pattern, extended );
		var expected = TextSpans( unrestricted.Match( input ) );
		Assert.NotEmpty( expected );
		foreach ( var limit in new[] { 1, 8, 32 } ) {
			var bounded = Compile( name, pattern, extended, limit: limit );
			var text = bounded.Match( input );
			var bytes = await bounded.MatchAsync( prepared );
			Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, text.Diagnostic!.Code );
			Assert.Equal( RegularExpressionDiagnosticCode.MatchResourceLimitExceeded, bytes.Diagnostic!.Code );
			Assert.Null( text.Match );
			Assert.Null( bytes.Match );
		}
		using var cancelled = new CancellationTokenSource();
		cancelled.Cancel();
		await Assert.ThrowsAnyAsync<OperationCanceledException>( async () => { _ = await unrestricted.MatchAsync( prepared, cancellationToken: cancelled.Token ); } );
		AssertSpans( ByteCoordinates( input, expected ), ByteSpans( await unrestricted.MatchAsync( prepared ) ) );
	}

	[Fact]
	public async Task ConcurrentProfilesSharePreparedInputWithoutSharingCasePolicy() {
		const string input = "iL·";
		var prepared = RegularExpressionPreparedByteInput.Prepare( Encoding.UTF8.GetBytes( input ) );
		var jobs = Languages().Select( row => Task.Run( async () => {
			var name = (string)row[0];
			var expression = Compile( name, "I([[.L·.]])", fold: true );
			var result = await expression.MatchAsync( prepared );
			AssertSpans( name == "tr_TR.UTF-8" ? [] : [[0, 4], [1, 4]], ByteSpans( result ) );
			var raw = RegularExpressionPreparedByteInput.Prepare( new byte[] { (byte)'i', (byte)'L', 0xb7 }, new() { DecodingMode = TextDecodingMode.Bytes } );
			AssertSpans( name == "tr_TR.UTF-8" ? [] : [[0, 3], [1, 3]], ByteSpans( await expression.MatchAsync( raw ) ) );
		} ) );
		await Task.WhenAll( jobs );
	}
}
