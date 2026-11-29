namespace Icod.Expressions.Pcre;

internal sealed partial class PcreByteParser {
	private ReadOnlyMemory<byte> ReadAlternateWordControlVerbName( string verb, bool requireName, out string? wordName ) {
		var start = index;
		var name = new List<char>();
		var quoting = false;
		while ( index < source.Length ) {
			cancellationToken.ThrowIfCancellationRequested();
			if ( !quoting ) { SkipIgnoredPatternText( allowInlineComments: false ); }
			if ( index >= source.Length ) { break; }
			var value = source[index];
			if ( value == (byte)'\\' && index + 1 < source.Length ) {
				if ( source[index + 1] == (byte)'E' ) { index += 2; quoting = false; continue; }
				if ( !quoting && source[index + 1] == (byte)'Q' ) { index += 2; quoting = true; continue; }
			}
			if ( !quoting && value == (byte)')' ) { break; }
			if ( !quoting && value == (byte)'\\' ) {
				var opening = index++;
				AppendWordControlVerbEscape( name, opening );
				continue;
			}
			name.Add( wordSource![index++] );
		}
		if ( index == source.Length ) { throw Invalid( index, String.Concat( "unterminated ", verb, " name" ) ); }
		var rawLength = index - start;
		if ( rawLength > 65535 || requireName && rawLength == 0 ) {
			throw Invalid( index, String.Concat( verb, requireName ? " name must contain 1 to 65535 code units" : " name must contain at most 65535 code units" ) );
		}
		index++;
		// Keep a decoded-empty argument named, like an argument containing NUL.
		wordName = rawLength > 0 && name.Count == 0 ? "\0" : new string( name.ToArray() );
		return source.AsMemory( start, rawLength );
	}

	private void AppendWordControlVerbEscape( List<char> name, int offset ) {
		if ( index >= source.Length ) { throw Invalid( offset, "trailing backslash in control-verb name" ); }
		var value = source[index];
		var letter = value is >= (byte)'a' and <= (byte)'z' or >= (byte)'A' and <= (byte)'Z';
		var literalLetter = value is (byte)'a' or (byte)'c' or (byte)'e' or (byte)'f' or (byte)'n'
			or (byte)'r' or (byte)'t' or (byte)'o' or (byte)'x' or (byte)'N' or (byte)'u' or (byte)'U';
		if ( letter && !literalLetter ) { throw Invalid( offset, "control-verb name escapes must be literal" ); }
		PcreByteNode escaped;
		try { escaped = ParseEscape( offset, allowBadLiteral: false ); }
		catch ( PcreByteParseException error ) when ( error.Diagnostic.Code == PcreByteDiagnosticCode.UnsupportedSyntax ) {
			throw Invalid( offset, "control-verb name escape is not recognized" );
		}
		if ( escaped is ParsedAltBsuxLiteralBrace ) { name.Add( 'u' ); name.Add( '{' ); return; }
		if ( escaped is not PcreByteLiteral literal ) { throw Invalid( offset, "control-verb name escapes must be literal" ); }
		if ( literal.Value <= 0xFFFF ) { name.Add( (char)literal.Value ); return; }
		var supplementary = literal.Value - 0x10000;
		name.Add( (char)( 0xD800 + ( supplementary >> 10 ) ) );
		name.Add( (char)( 0xDC00 + ( supplementary & 0x3FF ) ) );
	}
}
