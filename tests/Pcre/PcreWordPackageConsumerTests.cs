using Icod.Expressions.PackageSmoke;
using Xunit;

namespace Icod.Expressions.Tests.Pcre;

public sealed class PcreWordPackageConsumerTests {
	public static IEnumerable<object[]> Cases() => PcreWordSmokeCases.All.Select( item => new object[] { item.Id } );

	[Theory]
	[MemberData( nameof( Cases ) )]
	public void WordConsumerPreservesNativeOutcomesAndDeclaredDiagnostics( int id ) {
		var item = PcreWordSmokeCases.All.Single( value => value.Id == id );
		if ( item.Expected.Kind is "M" or "N" ) {
			var source = item.Pattern.Select( unit => (ushort)unit ).ToArray();
			var subject = item.Subject.Select( unit => (ushort)unit ).ToArray();
			var native = item.Literal
				? PcreNative16Oracle.ExecuteLiteral( source, subject, item.Options.Utf16, (uint)item.Start,
					dotAll: item.Options.DotAll, multiline: item.Options.Multiline,
					noAutoCapture: item.Options.NoAutoCapture, ungreedy: item.Options.Ungreedy,
					extended: item.Options.Extended, extendedMore: item.Options.ExtendedMore,
					duplicateNames: item.Options.DuplicateNames, matchUnsetBackreference: item.Options.MatchUnsetBackreference,
					dollarEndOnly: item.Options.DollarEndOnly, altCircumflex: item.Options.AltCircumflex,
					firstLine: item.Options.FirstLine, caseless: item.Options.Caseless,
					noAutoPossess: item.Options.NoAutoPossess, noStartOptimize: item.Options.NoStartOptimize, noDotStarAnchor: item.Options.NoDotStarAnchor,
					altBsux: item.Options.AltBsux, extraAltBsux: item.Options.ExtraAltBsux, altVerbNames: item.Options.AltVerbNames, badEscapeIsLiteral: item.Options.BadEscapeIsLiteral, allowEmptyClass: item.Options.AllowEmptyClass, neverUtf: item.Options.NeverUtf, neverUcp: item.Options.NeverUcp, neverBackslashC: item.Options.NeverBackslashC, pythonOctal: item.Options.PythonOctal, noBackslashZero: item.Options.NoBackslashZero, escapedCrIsLf: item.Options.EscapedCrIsLf, anyCrLfNewline: item.Options.AnyCrLfNewline, bsrAnyCrLf: item.Options.BsrAnyCrLf, ucp: item.Options.Ucp, altExtendedClass: item.Options.AltExtendedClass, allowLookaroundBackslashK: item.Options.AllowLookaroundBackslashK, asciiBsD: item.Options.AsciiBsD, asciiBsS: item.Options.AsciiBsS, asciiBsW: item.Options.AsciiBsW, asciiPosix: item.Options.AsciiPosix, asciiDigit: item.Options.AsciiDigit, caselessRestricted: item.Options.CaselessRestricted )
				: PcreNative16Oracle.ExecuteSequencePolicies( source, subject, item.Options.Utf16, (uint)item.Start,
					item.Options.Policy.EndAnchored ? 2 : item.Options.Policy.NotEmpty ? 4 : 0,
					item.Options.Ucp, item.Options.AllowLookaroundBackslashK, item.Options.AltExtendedClass,
					item.Options.DotAll, item.Options.Multiline, item.Options.NoAutoCapture, item.Options.Ungreedy,
					item.Options.Extended, item.Options.ExtendedMore, item.Options.DuplicateNames, item.Options.MatchUnsetBackreference,
					item.Options.DollarEndOnly, item.Options.AltCircumflex, item.Options.FirstLine, item.Options.Caseless,
					item.Options.NoAutoPossess, item.Options.NoStartOptimize, item.Options.NoDotStarAnchor,
					item.Options.AltBsux, item.Options.ExtraAltBsux, item.Options.AltVerbNames, item.Options.BadEscapeIsLiteral, item.Options.AllowEmptyClass, item.Options.NeverUtf, item.Options.NeverUcp, item.Options.NeverBackslashC, item.Options.PythonOctal, item.Options.NoBackslashZero, item.Options.EscapedCrIsLf, item.Options.AnyCrLfNewline, item.Options.BsrAnyCrLf, asciiBsD: item.Options.AsciiBsD, asciiBsS: item.Options.AsciiBsS, asciiBsW: item.Options.AsciiBsW, asciiPosix: item.Options.AsciiPosix, asciiDigit: item.Options.AsciiDigit, caselessRestricted: item.Options.CaselessRestricted )[0];
			Assert.Equal( item.Expected.Kind, native.Kind );
			Assert.Equal( item.Expected.Captures, native.Captures );
			Assert.Equal( item.Expected.Mark, native.Mark );
		}
		Assert.Equal( item.Expected, PcreWordSmoke.Run( item ) );
	}

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void SubjectViewsAndOwnedResultsSurviveReuse( bool utf ) {
		PcreWordSmoke.VerifyObservedView( utf );
		PcreWordSmoke.VerifyReuse( utf );
	}

	[Theory]
	[InlineData( false, false )]
	[InlineData( false, true )]
	[InlineData( true, false )]
	[InlineData( true, true )]
	public void PreCancellationPropagatesFromTheConsumer( bool utf, bool compile ) =>
		Assert.Throws<OperationCanceledException>( () => PcreWordSmoke.VerifyCancellation( utf, compile ) );

	[Theory]
	[InlineData( false )]
	[InlineData( true )]
	public void InterruptedConsumerMatchCanBeReused( bool utf ) => PcreWordSmoke.VerifyInterruptedMatch( utf );
}
