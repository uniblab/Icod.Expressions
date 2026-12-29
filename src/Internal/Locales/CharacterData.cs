namespace Icod.Expressions.Internal.Locales;

internal enum DataKind { Ascii, International, Turkish }

internal static class CharacterData {
	internal const string SourceRevision = "74f59e9271cbb4071671e5a474e7d4f1622b186f";
	internal const string Revision = "glibc-2.41-74f59e9271cbb4071671e5a474e7d4f1622b186f";
	internal static ScalarData Read( DataKind kind, int scalar ) {
		ReadOnlySpan<int> starts = kind switch {
			DataKind.Ascii => AsciiData.Starts,
			DataKind.Turkish => TurkishData.Starts,
			_ => InternationalData.Starts
		};
		var run = starts.BinarySearch( scalar );
		if ( run < 0 ) { run = ~run - 1; }
		return kind switch {
			DataKind.Ascii => new( AsciiData.Masks[run], scalar + AsciiData.Upper[run], scalar + AsciiData.Lower[run], scalar + AsciiData.Next[run] ),
			DataKind.Turkish => new( TurkishData.Masks[run], scalar + TurkishData.Upper[run], scalar + TurkishData.Lower[run], scalar + TurkishData.Next[run] ),
			_ => new( InternationalData.Masks[run], scalar + InternationalData.Upper[run], scalar + InternationalData.Lower[run], scalar + InternationalData.Next[run] )
		};
	}
	internal static string RawHash( DataKind kind ) => kind switch {
		DataKind.Ascii => AsciiData.RawSha256,
		DataKind.Turkish => TurkishData.RawSha256,
		_ => InternationalData.RawSha256
	};
	internal static string ClosureHash( DataKind kind ) => kind switch {
		DataKind.Ascii => AsciiData.ClosureSha256,
		DataKind.Turkish => TurkishData.ClosureSha256,
		_ => InternationalData.ClosureSha256
	};
	internal readonly record struct ScalarData( int Mask, int Upper, int Lower, int Next );
}
