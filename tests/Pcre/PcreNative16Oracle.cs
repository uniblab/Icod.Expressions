using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;
using PCRE;

namespace Icod.Expressions.Tests.Pcre;

// Test-only native reference ABI. No managed width-16 matcher is implemented.
internal sealed record PcreNative16Protocol(
	string Kind, int ErrorCode, uint ErrorOffset, string Captures, string Mark, string Names,
	nuint JitSize, uint Options
);

internal static partial class PcreNative16Oracle {
	private const int MaximumUnits = 4096;

	internal static PcreNative16Protocol Execute( ushort[] pattern, ushort[] subject, int mode, uint offset ) =>
		ExecuteCore( pattern, subject, mode, offset, false, 0, 0 );

	internal static PcreNative16Protocol ExecuteLiteral( ushort[] pattern, ushort[] subject, bool utf, uint offset,
		int defaults = 0, int mask = 0, bool dotAll = false, bool multiline = false, bool noAutoCapture = false, bool ungreedy = false, bool extended = false, bool extendedMore = false, bool duplicateNames = false, bool matchUnsetBackreference = false, bool dollarEndOnly = false, bool altCircumflex = false, bool firstLine = false, bool caseless = false, bool noAutoPossess = false, bool noStartOptimize = false, bool noDotStarAnchor = false, bool altBsux = false, bool extraAltBsux = false, bool altVerbNames = false, bool badEscapeIsLiteral = false, bool allowEmptyClass = false, bool neverUtf = false, bool neverUcp = false, bool neverBackslashC = false, bool pythonOctal = false, bool noBackslashZero = false, bool escapedCrIsLf = false, bool anyCrLfNewline = false, bool bsrAnyCrLf = false, bool ucp = false, bool altExtendedClass = false, bool allowLookaroundBackslashK = false, bool asciiBsD = false, bool asciiBsS = false, bool asciiBsW = false, bool asciiPosix = false, bool asciiDigit = false, bool caselessRestricted = false ) =>
		ExecuteCore( pattern, subject, ( utf ? 1 : 0 ) | ( ucp ? 2 : 0 ) | ( allowLookaroundBackslashK ? 4 : 0 ), offset, true, defaults, mask, callerFlags: CallerFlags( dotAll, multiline, noAutoCapture, ungreedy, extended, extendedMore, duplicateNames, matchUnsetBackreference, dollarEndOnly, altCircumflex, firstLine, caseless, noAutoPossess, noStartOptimize, noDotStarAnchor ) | ( altBsux ? 2u : 0u ) | ( altVerbNames ? 0x400000u : 0u ) | ( allowEmptyClass ? 1u : 0u ) | LockoutFlags( neverUtf, neverUcp, neverBackslashC ), callerExtraFlags: ( extraAltBsux ? 32u : 0u ) | ( badEscapeIsLiteral ? 2u : 0u ) | NumericFlags( pythonOctal, noBackslashZero ) | ( escapedCrIsLf ? 0x10u : 0u ) | AsciiFlags( asciiBsD, asciiBsS, asciiBsW, asciiPosix, asciiDigit ) | ( caselessRestricted ? 0x80u : 0u ), callerNewline: anyCrLfNewline ? 5u : 2u, callerBsr: bsrAnyCrLf ? 2u : 1u, altExtendedClass: altExtendedClass );

	internal static PcreNative16Protocol ExecuteSequence( ushort[] pattern, ushort[] subject, bool utf, uint offset,
		int defaults = 0, int mask = 0, bool ucp = false, bool altExtendedClass = false, bool dotAll = false, bool multiline = false, bool noAutoCapture = false, bool ungreedy = false, bool extended = false, bool extendedMore = false, bool duplicateNames = false, bool matchUnsetBackreference = false, bool dollarEndOnly = false, bool altCircumflex = false, bool firstLine = false, bool caseless = false, bool noAutoPossess = false, bool noStartOptimize = false, bool noDotStarAnchor = false, bool altBsux = false, bool extraAltBsux = false, bool altVerbNames = false, bool badEscapeIsLiteral = false, bool allowEmptyClass = false, bool neverUtf = false, bool neverUcp = false, bool neverBackslashC = false, bool pythonOctal = false, bool noBackslashZero = false, bool escapedCrIsLf = false, bool anyCrLfNewline = false, bool bsrAnyCrLf = false, bool allowLookaroundBackslashK = false, bool asciiBsD = false, bool asciiBsS = false, bool asciiBsW = false, bool asciiPosix = false, bool asciiDigit = false, bool caselessRestricted = false ) => ExecuteCore( pattern, subject,
		( utf ? 1 : 0 ) | ( ucp ? 2 : 0 ) | ( allowLookaroundBackslashK ? 4 : 0 ), offset, false, defaults, mask, altExtendedClass: altExtendedClass, callerFlags: CallerFlags( dotAll, multiline, noAutoCapture, ungreedy, extended, extendedMore, duplicateNames, matchUnsetBackreference, dollarEndOnly, altCircumflex, firstLine, caseless, noAutoPossess, noStartOptimize, noDotStarAnchor ) | ( altBsux ? 2u : 0u ) | ( altVerbNames ? 0x400000u : 0u ) | ( allowEmptyClass ? 1u : 0u ) | LockoutFlags( neverUtf, neverUcp, neverBackslashC ), callerExtraFlags: ( extraAltBsux ? 32u : 0u ) | ( badEscapeIsLiteral ? 2u : 0u ) | NumericFlags( pythonOctal, noBackslashZero ) | ( escapedCrIsLf ? 0x10u : 0u ) | AsciiFlags( asciiBsD, asciiBsS, asciiBsW, asciiPosix, asciiDigit ) | ( caselessRestricted ? 0x80u : 0u ), callerNewline: anyCrLfNewline ? 5u : 2u, callerBsr: bsrAnyCrLf ? 2u : 1u );

	internal static PcreNative16Protocol[] ExecuteSequencePolicies( ushort[] pattern, ushort[] subject, bool utf,
		uint offset, int defaults = 0, bool ucp = false, bool allowLookaroundBackslashK = false, bool altExtendedClass = false,
		bool dotAll = false, bool multiline = false, bool noAutoCapture = false, bool ungreedy = false, bool extended = false, bool extendedMore = false, bool duplicateNames = false, bool matchUnsetBackreference = false, bool dollarEndOnly = false, bool altCircumflex = false, bool firstLine = false, bool caseless = false, bool noAutoPossess = false, bool noStartOptimize = false, bool noDotStarAnchor = false, bool altBsux = false, bool extraAltBsux = false, bool altVerbNames = false, bool badEscapeIsLiteral = false, bool allowEmptyClass = false, bool neverUtf = false, bool neverUcp = false, bool neverBackslashC = false, bool pythonOctal = false, bool noBackslashZero = false, bool escapedCrIsLf = false, bool anyCrLfNewline = false, bool bsrAnyCrLf = false, bool asciiBsD = false, bool asciiBsS = false, bool asciiBsW = false, bool asciiPosix = false, bool asciiDigit = false, bool caselessRestricted = false ) {
		var results = new PcreNative16Protocol[64];
		ExecuteCore( pattern, subject, ( utf ? 1 : 0 ) | ( ucp ? 2 : 0 ) | ( allowLookaroundBackslashK ? 4 : 0 ),
			offset, false, defaults, 0, results, altExtendedClass, callerFlags: CallerFlags( dotAll, multiline, noAutoCapture, ungreedy, extended, extendedMore, duplicateNames, matchUnsetBackreference, dollarEndOnly, altCircumflex, firstLine, caseless, noAutoPossess, noStartOptimize, noDotStarAnchor ) | ( altBsux ? 2u : 0u ) | ( altVerbNames ? 0x400000u : 0u ) | ( allowEmptyClass ? 1u : 0u ) | LockoutFlags( neverUtf, neverUcp, neverBackslashC ), callerExtraFlags: ( extraAltBsux ? 32u : 0u ) | ( badEscapeIsLiteral ? 2u : 0u ) | NumericFlags( pythonOctal, noBackslashZero ) | ( escapedCrIsLf ? 0x10u : 0u ) | AsciiFlags( asciiBsD, asciiBsS, asciiBsW, asciiPosix, asciiDigit ) | ( caselessRestricted ? 0x80u : 0u ), callerNewline: anyCrLfNewline ? 5u : 2u, callerBsr: bsrAnyCrLf ? 2u : 1u );
		return results;
	}

	internal static PcreNative16Protocol[] ExecuteLiteralPolicies( ushort[] pattern, ushort[] subject, bool utf,
		uint offset, int defaults = 0, bool firstLine = false, bool caseless = false, bool noAutoPossess = false, bool noStartOptimize = false, bool noDotStarAnchor = false, bool altBsux = false, bool extraAltBsux = false, bool altVerbNames = false, bool badEscapeIsLiteral = false, bool allowEmptyClass = false, bool neverUtf = false, bool neverUcp = false, bool neverBackslashC = false, bool pythonOctal = false, bool noBackslashZero = false, bool escapedCrIsLf = false, bool anyCrLfNewline = false, bool bsrAnyCrLf = false, bool ucp = false, bool altExtendedClass = false, bool allowLookaroundBackslashK = false, bool asciiBsD = false, bool asciiBsS = false, bool asciiBsW = false, bool asciiPosix = false, bool asciiDigit = false, bool caselessRestricted = false ) {
		var results = new PcreNative16Protocol[64];
		ExecuteCore( pattern, subject, ( utf ? 1 : 0 ) | ( ucp ? 2 : 0 ) | ( allowLookaroundBackslashK ? 4 : 0 ), offset, true, defaults, 0, results, callerFlags: ( firstLine ? 0x100u : 0u ) | ( caseless ? 0x8u : 0u ) | OptimizationFlags( noAutoPossess, noStartOptimize, noDotStarAnchor ) | ( altBsux ? 2u : 0u ) | ( altVerbNames ? 0x400000u : 0u ) | ( allowEmptyClass ? 1u : 0u ) | LockoutFlags( neverUtf, neverUcp, neverBackslashC ), callerExtraFlags: ( extraAltBsux ? 32u : 0u ) | ( badEscapeIsLiteral ? 2u : 0u ) | NumericFlags( pythonOctal, noBackslashZero ) | ( escapedCrIsLf ? 0x10u : 0u ) | AsciiFlags( asciiBsD, asciiBsS, asciiBsW, asciiPosix, asciiDigit ) | ( caselessRestricted ? 0x80u : 0u ), callerNewline: anyCrLfNewline ? 5u : 2u, callerBsr: bsrAnyCrLf ? 2u : 1u, altExtendedClass: altExtendedClass );
		return results;
	}

	internal static PcreNative16Protocol[] ExecuteSequenceStarts( ushort[] pattern, ushort[] subject, bool utf,
		int defaults = 0, int mask = 0, bool ucp = false, bool badEscapeIsLiteral = false, bool allowEmptyClass = false, bool neverUtf = false, bool neverUcp = false, bool neverBackslashC = false, bool pythonOctal = false, bool noBackslashZero = false, bool escapedCrIsLf = false, bool anyCrLfNewline = false, bool bsrAnyCrLf = false, bool allowLookaroundBackslashK = false, bool altExtendedClass = false, bool asciiBsD = false, bool asciiBsS = false, bool asciiBsW = false, bool asciiPosix = false, bool asciiDigit = false, bool caselessRestricted = false, bool caseless = false ) {
		ArgumentNullException.ThrowIfNull( subject );
		if ( subject.Length > MaximumUnits ) { throw new ArgumentOutOfRangeException( nameof( subject ) ); }
		var results = new PcreNative16Protocol[subject.Length + 1];
		ExecuteCore( pattern, subject, ( utf ? 1 : 0 ) | ( ucp ? 2 : 0 ) | ( allowLookaroundBackslashK ? 4 : 0 ), 0, false, defaults, mask,
			results, everyStart: true, callerFlags: ( caseless ? 0x8u : 0u ) | ( allowEmptyClass ? 1u : 0u ) | LockoutFlags( neverUtf, neverUcp, neverBackslashC ), callerExtraFlags: ( badEscapeIsLiteral ? 2u : 0u ) | NumericFlags( pythonOctal, noBackslashZero ) | ( escapedCrIsLf ? 0x10u : 0u ) | AsciiFlags( asciiBsD, asciiBsS, asciiBsW, asciiPosix, asciiDigit ) | ( caselessRestricted ? 0x80u : 0u ), callerNewline: anyCrLfNewline ? 5u : 2u, callerBsr: bsrAnyCrLf ? 2u : 1u, altExtendedClass: altExtendedClass );
		return results;
	}

	internal static PcreNative16Protocol[] ExecuteLiteralStartPolicies( ushort[] pattern, ushort[] subject, bool utf,
		int defaults = 0, bool firstLine = false, bool caseless = false, bool noAutoPossess = false, bool noStartOptimize = false, bool noDotStarAnchor = false, bool altBsux = false, bool extraAltBsux = false, bool altVerbNames = false, bool badEscapeIsLiteral = false, bool allowEmptyClass = false, bool neverUtf = false, bool neverUcp = false, bool neverBackslashC = false, bool pythonOctal = false, bool noBackslashZero = false, bool escapedCrIsLf = false, bool anyCrLfNewline = false, bool bsrAnyCrLf = false, bool ucp = false, bool altExtendedClass = false, bool allowLookaroundBackslashK = false, bool asciiBsD = false, bool asciiBsS = false, bool asciiBsW = false, bool asciiPosix = false, bool asciiDigit = false, bool caselessRestricted = false ) {
		ArgumentNullException.ThrowIfNull( subject );
		if ( subject.Length > 64 ) { throw new ArgumentOutOfRangeException( nameof( subject ) ); }
		var results = new PcreNative16Protocol[(subject.Length + 1) * 64];
		ExecuteCore( pattern, subject, ( utf ? 1 : 0 ) | ( ucp ? 2 : 0 ) | ( allowLookaroundBackslashK ? 4 : 0 ), 0, true, defaults, 0, results,
			callerFlags: ( firstLine ? 0x100u : 0u ) | ( caseless ? 0x8u : 0u ) | OptimizationFlags( noAutoPossess, noStartOptimize, noDotStarAnchor ) | ( altBsux ? 2u : 0u ) | ( altVerbNames ? 0x400000u : 0u ) | ( allowEmptyClass ? 1u : 0u ) | LockoutFlags( neverUtf, neverUcp, neverBackslashC ), startPolicies: true, callerExtraFlags: ( extraAltBsux ? 32u : 0u ) | ( badEscapeIsLiteral ? 2u : 0u ) | NumericFlags( pythonOctal, noBackslashZero ) | ( escapedCrIsLf ? 0x10u : 0u ) | AsciiFlags( asciiBsD, asciiBsS, asciiBsW, asciiPosix, asciiDigit ) | ( caselessRestricted ? 0x80u : 0u ), callerNewline: anyCrLfNewline ? 5u : 2u, callerBsr: bsrAnyCrLf ? 2u : 1u, altExtendedClass: altExtendedClass );
		return results;
	}

	internal static PcreNative16Protocol[] ExecuteSequenceStartPolicies( ushort[] pattern, ushort[] subject, bool utf,
		int defaults = 0, bool ucp = false, bool allowLookaroundBackslashK = false, bool dotAll = false, bool multiline = false, bool noAutoCapture = false, bool ungreedy = false, bool extended = false, bool extendedMore = false, bool altExtendedClass = false, bool duplicateNames = false, bool matchUnsetBackreference = false, bool dollarEndOnly = false, bool altCircumflex = false, bool firstLine = false, bool caseless = false, bool noAutoPossess = false, bool noStartOptimize = false, bool noDotStarAnchor = false, bool altBsux = false, bool extraAltBsux = false, bool altVerbNames = false, bool badEscapeIsLiteral = false, bool allowEmptyClass = false, bool neverUtf = false, bool neverUcp = false, bool neverBackslashC = false, bool pythonOctal = false, bool noBackslashZero = false, bool escapedCrIsLf = false, bool anyCrLfNewline = false, bool bsrAnyCrLf = false, bool asciiBsD = false, bool asciiBsS = false, bool asciiBsW = false, bool asciiPosix = false, bool asciiDigit = false, bool caselessRestricted = false ) {
		ArgumentNullException.ThrowIfNull( subject );
		if ( subject.Length > 64 ) { throw new ArgumentOutOfRangeException( nameof( subject ) ); }
		var results = new PcreNative16Protocol[(subject.Length + 1) * 64];
		ExecuteCore( pattern, subject, ( utf ? 1 : 0 ) | ( ucp ? 2 : 0 ) | ( allowLookaroundBackslashK ? 4 : 0 ),
			0, false, defaults, 0, results, altExtendedClass: altExtendedClass, callerFlags: CallerFlags( dotAll, multiline, noAutoCapture, ungreedy, extended, extendedMore, duplicateNames, matchUnsetBackreference, dollarEndOnly, altCircumflex, firstLine, caseless, noAutoPossess, noStartOptimize, noDotStarAnchor ) | ( altBsux ? 2u : 0u ) | ( altVerbNames ? 0x400000u : 0u ) | ( allowEmptyClass ? 1u : 0u ) | LockoutFlags( neverUtf, neverUcp, neverBackslashC ), startPolicies: true, callerExtraFlags: ( extraAltBsux ? 32u : 0u ) | ( badEscapeIsLiteral ? 2u : 0u ) | NumericFlags( pythonOctal, noBackslashZero ) | ( escapedCrIsLf ? 0x10u : 0u ) | AsciiFlags( asciiBsD, asciiBsS, asciiBsW, asciiPosix, asciiDigit ) | ( caselessRestricted ? 0x80u : 0u ), callerNewline: anyCrLfNewline ? 5u : 2u, callerBsr: bsrAnyCrLf ? 2u : 1u );
		return results;
	}

	private static uint AsciiFlags( bool digit, bool space, bool word, bool posix, bool hexDigit ) =>
		( digit ? 0x100u : 0u ) | ( space ? 0x200u : 0u ) | ( word ? 0x400u : 0u ) | ( posix ? 0x800u : 0u ) | ( hexDigit ? 0x1000u : 0u );

	private static uint CallerFlags( bool dotAll, bool multiline, bool noAutoCapture, bool ungreedy, bool extended, bool extendedMore, bool duplicateNames, bool matchUnsetBackreference, bool dollarEndOnly, bool altCircumflex, bool firstLine, bool caseless, bool noAutoPossess, bool noStartOptimize, bool noDotStarAnchor ) =>
		( dotAll ? 0x20u : 0u ) | ( multiline ? 0x400u : 0u ) | ( noAutoCapture ? 0x2000u : 0u ) | ( ungreedy ? 0x40000u : 0u )
		| ( extended ? 0x80u : 0u ) | ( extendedMore ? 0x01000000u : 0u )
		| ( duplicateNames ? 0x40u : 0u ) | ( matchUnsetBackreference ? 0x200u : 0u )
		| ( dollarEndOnly ? 0x10u : 0u ) | ( altCircumflex ? 0x200000u : 0u ) | ( firstLine ? 0x100u : 0u ) | ( caseless ? 0x8u : 0u ) | OptimizationFlags( noAutoPossess, noStartOptimize, noDotStarAnchor );

	private static uint NumericFlags( bool pythonOctal, bool noBackslashZero ) =>
		( pythonOctal ? 0x2000u : 0u ) | ( noBackslashZero ? 0x4000u : 0u );

	private static uint LockoutFlags( bool neverUtf, bool neverUcp, bool neverBackslashC ) =>
		( neverUtf ? 0x1000u : 0u ) | ( neverUcp ? 0x800u : 0u ) | ( neverBackslashC ? 0x100000u : 0u );

	private static uint OptimizationFlags( bool noAutoPossess, bool noStartOptimize, bool noDotStarAnchor ) =>
		( noAutoPossess ? 0x4000u : 0u ) | ( noStartOptimize ? 0x10000u : 0u ) | ( noDotStarAnchor ? 0x8000u : 0u );

	private static PcreNative16Protocol ExecuteCore( ushort[] pattern, ushort[] subject, int mode, uint offset,
		bool literal, int defaults, int mask, PcreNative16Protocol[]? policies = null, bool altExtendedClass = false, bool everyStart = false,
		uint callerFlags = 0, bool startPolicies = false, uint callerExtraFlags = 0, uint callerNewline = 2, uint callerBsr = 1 ) {
		ArgumentNullException.ThrowIfNull( pattern );
		ArgumentNullException.ThrowIfNull( subject );
		if ( mode < 0 || ( mode & ~7 ) != 0 ) { throw new ArgumentOutOfRangeException( nameof( mode ) ); }
		if ( defaults is < 0 or > 63 ) { throw new ArgumentOutOfRangeException( nameof( defaults ) ); }
		if ( mask is < 0 or > 63 ) { throw new ArgumentOutOfRangeException( nameof( mask ) ); }
		if ( pattern.Length > MaximumUnits ) { throw new ArgumentOutOfRangeException( nameof( pattern ) ); }
		if ( subject.Length > MaximumUnits ) { throw new ArgumentOutOfRangeException( nameof( subject ) ); }
		if ( IntPtr.Size != 8 || !AbiLayout().SequenceEqual( new[] { 64, 40, 80, 16, 24, 56, 32, 32, 56, 64, 8 } ) ) {
			throw new PlatformNotSupportedException( "The pinned native reference ABI requires the qualified 64-bit layout." );
		}
		using var module = new NativeModule();
		using var patternMemory = NativeMemory.ForUnits( pattern );
		using var subjectMemory = NativeMemory.ForUnits( subject );
		var input = new CompileInput {
			Pattern = patternMemory.Pointer, Length = (uint)pattern.Length,
			Flags = ( ( mode & 1 ) != 0 ? 0x80000u : 0u ) | ( ( mode & 2 ) != 0 ? 0x20000u : 0u )
				| ( altExtendedClass ? 0x08000000u : 0u ) | ( literal ? 0x02000000u : 0u ) | ( ( defaults & 1 ) != 0 ? 0x80000000u : 0u )
				| ( ( defaults & 2 ) != 0 ? 0x20000000u : 0u ) | callerFlags,
			JitFlags = 1, Newline = callerNewline, Bsr = callerBsr, NestLimit = 512, MaxPatternLength = MaximumUnits,
			ExtraOptions = ( ( mode & 4 ) != 0 ? 64u : 0u ) | callerExtraFlags, MaxLookbehind = 255,
			MaxCompiledLength = 1_048_576, OptimizationCount = 0, Optimizations = 0
		};
		var compiled = new CompileResult { Code = 0, Error = 0, ErrorOffset = 0, Captures = 0, Names = 0, EntrySize = 0, NameTable = 0 };
		try {
			module.Compile( ref input, ref compiled );
			if ( compiled.Code == 0 ) {
				var error = new PcreNative16Protocol( "E", compiled.Error, compiled.ErrorOffset, "", "", "", 0, 0 );
				if ( policies is not null ) { Array.Fill( policies, error ); }
				return error;
			}
			if ( compiled.Error != 0 || compiled.Captures > 256 || compiled.Names > 256 ) {
				throw new InvalidOperationException( "Unexpected native compile metadata." );
			}
			using var info = new NativeMemory( 8 );
			CheckInfo( module, compiled.Code, 0, info.Pointer );
			var options = unchecked( (uint)Marshal.ReadInt32( info.Pointer ) );
			CheckInfo( module, compiled.Code, 10, info.Pointer );
			var jitSize = checked( (nuint)unchecked( (ulong)Marshal.ReadInt64( info.Pointer ) ) );
			using var vector = new NativeMemory( checked( ( (int)compiled.Captures + 1 ) * 2 * IntPtr.Size ) );
			// Keep one native code/module/subject lifetime for the complete query row.
			// Each call still owns its match state and materializes captures and labels
			// before the next call; no cross-test cache or shared native session exists.
			if ( policies is null ) { return Match( mask, offset ); }
			for ( var current = 0; current < policies.Length; current++ ) {
				policies[current] = Match( startPolicies ? current % 64 : everyStart ? mask : current,
					startPolicies ? (uint)(current / 64) : everyStart ? (uint)current : offset );
			}
			return policies[everyStart || startPolicies ? 0 : mask];

			PcreNative16Protocol Match( int currentMask, uint currentOffset ) {
				var matchInput = new MatchInput {
					Code = compiled.Code, Subject = subjectMemory.Pointer, Length = (uint)subject.Length,
					Start = currentOffset, Options = (uint)PcreNativeMatchPolicy.Options( defaults, currentMask ),
					Settings = new MatchSettings { Limit = 1_000_000, Depth = 1024, Heap = 65536, OffsetLimit = 0, JitStack = 0 },
					Vector = vector.Pointer, Callout = 0, CalloutData = 0
				};
				var matched = new MatchResult { Code = 0, Mark = 0 };
				module.Match( ref matchInput, ref matched );
				if ( matched.Code < 0 && matched.Code != -1 ) {
					return new( "X", matched.Code, 0, "", "", "", jitSize, options );
				}
				if ( matched.Code == 0 ) { throw new InvalidOperationException( "Native capture vector is unexpectedly too small." ); }
				var names = ReadNames( compiled, pattern.Length );
				if ( matched.Code == -1 ) { return new( "N", 0, 0, "", "", names, jitSize, options ); }
				var captures = new List<string>();
				for ( var i = 0; i <= compiled.Captures; i++ ) {
					var start = unchecked( (ulong)Marshal.ReadInt64( vector.Pointer, checked( i * 16 ) ) );
					if ( start == UInt64.MaxValue ) { captures.Add( "-" ); continue; }
					var end = unchecked( (ulong)Marshal.ReadInt64( vector.Pointer, checked( i * 16 + 8 ) ) );
					if ( start > (ulong)subject.Length || end > (ulong)subject.Length ) {
						throw new InvalidOperationException( "Native capture endpoint exceeds the original subject." );
					}
					captures.Add( String.Concat( start.ToString( CultureInfo.InvariantCulture ), ":",
						( (long)end - (long)start ).ToString( CultureInfo.InvariantCulture ) ) );
				}
				return new( "M", 0, 0, String.Join( ",", captures ), ReadWords( matched.Mark, pattern.Length + 1 ), names, jitSize, options );
			}
		}
		finally {
			if ( compiled.Code != 0 ) { module.FreeCode( compiled.Code ); }
		}
	}

	internal static int[] AbiLayout() => new[] {
		Marshal.SizeOf<CompileInput>(), Marshal.SizeOf<CompileResult>(), Marshal.SizeOf<MatchInput>(),
		Marshal.SizeOf<MatchResult>(), Marshal.SizeOf<MatchSettings>(),
		Offset<CompileInput>( nameof( CompileInput.Optimizations ) ),
		Offset<CompileResult>( nameof( CompileResult.NameTable ) ),
		Offset<MatchInput>( nameof( MatchInput.Settings ) ), Offset<MatchInput>( nameof( MatchInput.Vector ) ),
		Offset<MatchInput>( nameof( MatchInput.Callout ) ), Offset<MatchResult>( nameof( MatchResult.Mark ) )
	};
	private static int Offset<T>( string name ) where T : struct => checked( (int)Marshal.OffsetOf<T>( name ) );
	private static void CheckInfo( NativeModule module, nint code, uint key, nint data ) {
		if ( module.Info( code, key, data ) != 0 ) { throw new InvalidOperationException( "Native pattern-info query failed." ); }
	}
	private static string ReadNames( CompileResult compiled, int patternLength ) {
		if ( compiled.Names == 0 ) { return ""; }
		if ( compiled.NameTable == 0 || compiled.EntrySize < 2 || compiled.EntrySize > patternLength + 2 ) {
			throw new InvalidOperationException( "Invalid native name table." );
		}
		var entries = new List<string>();
		for ( var i = 0u; i < compiled.Names; i++ ) {
			var entry = compiled.NameTable + checked( (int)( i * compiled.EntrySize * 2 ) );
			var number = unchecked( (ushort)Marshal.ReadInt16( entry ) );
			if ( number == 0 || number > compiled.Captures ) { throw new InvalidOperationException( "Invalid native named slot." ); }
			entries.Add( String.Concat( ReadWords( entry + 2, checked( (int)compiled.EntrySize - 1 ) ), "=",
				number.ToString( CultureInfo.InvariantCulture ) ) );
		}
		return String.Join( ";", entries );
	}
	private static string ReadWords( nint pointer, int maximumUnits ) {
		if ( pointer == 0 ) { return ""; }
		var result = new StringBuilder();
		for ( var i = 0; i < maximumUnits; i++ ) {
			var unit = unchecked( (ushort)Marshal.ReadInt16( pointer, checked( i * 2 ) ) );
			if ( unit == 0 ) { return result.ToString(); }
			result.Append( unit.ToString( "X4", CultureInfo.InvariantCulture ) );
		}
		throw new InvalidOperationException( "Native word string has no bounded terminator." );
	}

	[StructLayout( LayoutKind.Sequential )]
	private struct CompileInput {
		public nint Pattern;
		public uint Length, Flags, JitFlags, Newline, Bsr, NestLimit, MaxPatternLength, ExtraOptions,
			MaxLookbehind, MaxCompiledLength, OptimizationCount;
		public nint Optimizations;
	}
	[StructLayout( LayoutKind.Sequential )]
	private struct CompileResult {
		public nint Code;
		public int Error;
		public uint ErrorOffset, Captures, Names, EntrySize;
		public nint NameTable;
	}
	[StructLayout( LayoutKind.Sequential )]
	private struct MatchSettings {
		public uint Limit, Depth, Heap, OffsetLimit;
		public nint JitStack;
	}
	[StructLayout( LayoutKind.Sequential )]
	private struct MatchInput {
		public nint Code, Subject;
		public uint Length, Start, Options;
		public MatchSettings Settings;
		public nint Vector, Callout, CalloutData;
	}
	[StructLayout( LayoutKind.Sequential )]
	private struct MatchResult {
		public int Code;
		public nint Mark;
	}
	[UnmanagedFunctionPointer( CallingConvention.Cdecl )]
	private delegate void CompileFunction( ref CompileInput input, ref CompileResult result );
	[UnmanagedFunctionPointer( CallingConvention.Cdecl )]
	private delegate void MatchFunction( ref MatchInput input, ref MatchResult result );
	[UnmanagedFunctionPointer( CallingConvention.Cdecl )]
	private delegate void FreeFunction( nint code );
	[UnmanagedFunctionPointer( CallingConvention.Cdecl )]
	private delegate int InfoFunction( nint code, uint key, nint result );

	private sealed class NativeModule : IDisposable {
		private readonly nint handle;
		internal readonly CompileFunction Compile;
		internal readonly MatchFunction Match;
		internal readonly FreeFunction FreeCode;
		internal readonly InfoFunction Info;
		internal NativeModule( bool word = true ) {
			var width = word ? "16" : "8";
			handle = NativeLibrary.Load( "PCRE.NET.Native", typeof( PcreRegex ).Assembly, null );
			try {
				Compile = Export<CompileFunction>( $"pcrenet_compile_{width}" );
				Match = Export<MatchFunction>( $"pcrenet_match_{width}" );
				FreeCode = Export<FreeFunction>( $"pcrenet_code_free_{width}" );
				Info = Export<InfoFunction>( $"pcrenet_pattern_info_{width}" );
			}
			catch { NativeLibrary.Free( handle ); throw; }
		}
		private T Export<T>( string name ) where T : Delegate => Marshal.GetDelegateForFunctionPointer<T>( NativeLibrary.GetExport( handle, name ) );
		public void Dispose() => NativeLibrary.Free( handle );
	}
	private sealed class NativeMemory : SafeHandleZeroOrMinusOneIsInvalid {
		internal NativeMemory( int bytes ) : base( true ) {
			SetHandle( Marshal.AllocHGlobal( Math.Max( bytes, 8 ) ) );
		}
		internal nint Pointer => DangerousGetHandle();
		internal static NativeMemory ForUnits( ushort[] values ) {
			var memory = new NativeMemory( checked( ( values.Length + 1 ) * 2 ) );
			try {
				for ( var i = 0; i < values.Length; i++ ) { Marshal.WriteInt16( memory.Pointer, checked( i * 2 ), unchecked( (short)values[i] ) ); }
				Marshal.WriteInt16( memory.Pointer, checked( values.Length * 2 ), 0 );
				return memory;
			}
			catch { memory.Dispose(); throw; }
		}
		protected override bool ReleaseHandle() { Marshal.FreeHGlobal( handle ); return true; }
	}
}
