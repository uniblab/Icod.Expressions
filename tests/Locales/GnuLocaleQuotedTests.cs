using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;
using Icod.Expressions.Locales;
using Xunit;
using static Icod.Expressions.Tests.Conformance.PosixMatchAssertions;
using static Icod.Expressions.Tests.Locales.GnuLocaleCorpus;

namespace Icod.Expressions.Tests.Locales;

public sealed class GnuLocaleQuotedTests {
	private sealed record Probe( string Id, string Letter, string Subject, bool Quoted, bool Fold ) {
		internal string Pattern => Quoted ? $@"^(\{Letter})$" : $"^({Letter})$";
	}

	private static readonly Probe[] Cases = Expand().ToArray();
	private static readonly RegularExpressionInputOptions Raw = new() { DecodingMode = TextDecodingMode.Bytes };

	public static IEnumerable<object[]> Compositions() =>
		from syntax in Syntaxes from language in Languages select new object[] { syntax, language };

	public static IEnumerable<object[]> StrictGrammars() => LocaleCollationTests.Grammars();

	private static IEnumerable<Probe> Expand() {
		foreach ( var row in Rows( "GnuQuotedLetters.tsv" ) ) {
			var letters = row[1].Split( '|' );
			string[] subjects = row[0] is "b" or "s" or "w" ? [..letters, "_", "!", " "] : letters;
			for ( var i = 0; i < letters.Length; i++ ) {
				for ( var j = 0; j < subjects.Length; j++ ) {
					for ( var quote = 0; quote <= 1; quote++ ) {
						for ( var fold = 0; fold <= 1; fold++ ) {
							var id = FormattableString.Invariant( $"{row[0]}-{i + 1}-{j + 1}-{quote}-{fold}" );
							yield return new( id, letters[i], subjects[j], quote != 0, fold != 0 );
						}
					}
				}
			}
		}
	}

	// Independent directed upper mappings for the bounded alphabet. Keep sharp S
	// and Kelvin sign distinct from their lowercase partners in the GNU policy.
	private static string Upper( string value, string language ) => value switch {
		"i" when language == "tr_TR" => "İ",
		"ı" => "I", "ſ" => "S", "é" => "É", "č" => "Č", "ä" => "Ä",
		"σ" or "ς" => "Σ", "𐐨" => "𐐀",
		_ when value[0] is >= 'a' and <= 'z' => ((char)(value[0] - 'a' + 'A')).ToString(),
		_ => value
	};

	private static bool Operators( string syntax ) => syntax is not ("Awk" or "PosixAwk");

	// Interpret operators in the original pattern before applying case comparison.
	private static bool ManagedMatch( Probe item, string syntax, string language ) {
		if ( item.Quoted && Operators( syntax ) ) {
			switch ( item.Letter ) {
				case "s": return item.Subject == " ";
				case "S": return item.Subject != " ";
				case "w": return item.Subject is not ("!" or " ");
				case "W": return item.Subject is "!" or " ";
				case "b": case "B": return false; // Assertions cannot consume the anchored scalar.
			}
		}
		return item.Fold ? Upper( item.Letter, language ) == Upper( item.Subject, language ) : item.Letter == item.Subject;
	}

	private static bool NativeMatch( Probe item, string syntax, string language ) {
		if ( item.Quoted && item.Fold ) {
			// The native tokenizer sees S after the long s contracts to one byte.
			if ( item.Letter == "ſ" && Operators( syntax ) ) { return item.Subject != " "; }
			var ordinary = !Operators( syntax ) || item.Letter is not ("b" or "s" or "w");
			if ( ordinary && item.Letter[0] is >= 'a' and <= 'z' ) {
				// Turkish i expands to a multibyte İ and escapes the single-byte mismatch.
				if ( item.Letter != "i" || language != "tr_TR" ) { return false; }
			}
		}
		return ManagedMatch( item, syntax, language );
	}

	[Fact]
	public void BothNativeBuildsKeepSeparateRegisterAndSuppressionEvidence() {
		var matrix = ReadResults( "GnuQuotedResults.tsv" );
		Assert.Equal( 704, Cases.Length );
		Assert.Equal( 704, Cases.Select( item => item.Id ).Distinct().Count() );
		Assert.Equal( 69, Cases.Select( item => item.Letter ).Distinct().Count() );
		Assert.Equal( 52, Cases.Select( item => item.Letter ).Distinct().Count( letter => letter[0] < 128 ) );
		Assert.Equal( 704 * 13 * 4, matrix.Count );
		var ordinary = 0;
		var disabled = 0;
		var longS = 0;
		var nativeHits = 0;
		foreach ( var item in Cases ) {
			foreach ( var syntax in Syntaxes ) {
				foreach ( var language in Languages ) {
					var native = NativeMatch( item, syntax, language );
					var width = Utf8.GetByteCount( item.Subject );
					var whole = native ? $"M:0,{width}" : "N";
					var registers = native ? $"{whole};0,{width}" : "N";
					var actual = matrix[(item.Id, syntax, language)];
					Assert.True( new Native( registers, whole, registers, whole ) == actual,
						$"{item.Id} {syntax} {language} expected {registers} and {whole}, got {actual}." );
					if ( native ) { nativeHits++; }
					if ( native == ManagedMatch( item, syntax, language ) ) { continue; }
					Assert.True( item.Quoted && item.Fold );
					if ( native ) {
						Assert.Equal( "ſ", item.Letter );
						Assert.True( Operators( syntax ) );
						longS++;
					} else if ( item.Letter is "b" or "s" or "w" ) {
						Assert.False( Operators( syntax ) );
						disabled++;
					} else { ordinary++; }
				}
			}
		}
		Assert.Equal( 19_711, nativeHits );
		Assert.Equal( 2_405, ordinary );
		Assert.Equal( 56, disabled );
		Assert.Equal( 88, longS );
	}

	[Theory]
	[MemberData( nameof( Compositions ) )]
	public async Task OriginalSpellingDeterminesOperatorsAndFoldedLiterals( string syntax, string language ) {
		var dialect = new LocaleDialect( syntax, language );
		foreach ( var group in Cases.GroupBy( item => (item.Pattern, item.Fold) ) ) {
			foreach ( var suppress in new[] { false, true } ) {
				var expression = dialect.Compile( group.Key.Pattern, group.Key.Fold, suppress );
				Assert.Equal( 1, expression.CaptureCount );
				foreach ( var item in group ) {
					var hit = ManagedMatch( item, syntax, language );
					var text = item.Subject;
					var bytes = Utf8.GetBytes( text );
					int[][] Spans( int width ) => !hit ? [] : suppress ? [[0, width]] : [[0, width], [0, width]];
					var result = expression.Match( text );
					Assert.True( hit == result.IsMatch, $"{item.Id} {item.Pattern} on '{text}' with folding={item.Fold}." );
					AssertSpans( Spans( text.Length ), TextSpans( result ) );
					var prepared = ((IPreparedCompiledRegularExpression)expression).MatchPrepared( PreparedRegexInput.Prepare( text ),
						new RegularExpressionMatchOptions { RequireMatchAtStart = true } );
					AssertSpans( Spans( text.Length ), TextSpans( prepared ) );
					AssertSpans( Spans( bytes.Length ), ByteSpans( expression.Match( bytes ) ) );
					var owned = await expression.MatchAsync( RegularExpressionPreparedByteInput.Prepare( bytes ),
						new RegularExpressionByteMatchOptions { RequireMatchAtStart = true } );
					AssertSpans( Spans( bytes.Length ), ByteSpans( owned ) );
					if ( text.Length == 1 && text[0] <= 255 ) {
						AssertSpans( Spans( 1 ), ByteSpans( expression.Match( new byte[] { (byte)text[0] }, Raw ) ) );
					}
					if ( !hit ) { continue; }
					Assert.Equal( text, result.Match!.Value );
					Assert.Equal( bytes, owned.Match!.Value.ToArray() );
					if ( !suppress ) {
						Assert.Equal( text, result.Match.Captures[0].Value );
						Assert.Equal( bytes, owned.Match.Captures[0].Value.ToArray() );
					}
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( Compositions ) )]
	public async Task PrefixRetriesAndReferencesKeepTheOriginalCapturedLetter( string syntax, string language ) {
		var dialect = new LocaleDialect( syntax, language );
		var digit = syntax is "Awk" or "PosixMinimalExtended";
		foreach ( var (letter, source, partner) in new[] {
			("q", "Q", "q"), ("Q", "q", "Q"), ("i", language == "tr_TR" ? "İ" : "I", "i"),
			("ı", "I", "ı"), ("ſ", "S", "s"), ("é", "É", "é"), ("𐐨", "𐐀", "𐐨"),
			("w", "W", "w"), ("s", "S", "s"), ("b", "B", "b")
		} ) {
			if ( Operators( syntax ) && letter is "w" or "s" or "b" ) { continue; }
			var input = String.Concat( "😀x!", digit ? "1" : "!", "x", source, digit ? "1" : partner );
			var bytes = Utf8.GetBytes( input );
			var prepared = RegularExpressionPreparedByteInput.Prepare( bytes );
			foreach ( var limit in new[] { int.MaxValue, 10000 } ) {
				foreach ( var suppress in new[] { false, true } ) {
					var expression = dialect.Compile( $@"x(\{letter})\1", true, suppress, limit );
					int[][] textSpans = suppress ? [[5, input.Length]] : [[5, input.Length], [6, 6 + source.Length]];
					int[][] byteSpans = suppress ? [[7, bytes.Length]] : [[7, bytes.Length], [8, 8 + Utf8.GetByteCount( source )]];
					AssertSpans( [], TextSpans( expression.Match( input, new() { StartIndex = 2, RequireMatchAtStart = true } ) ) );
					var text = await expression.MatchAsync( input, new() { StartIndex = 2 } );
					var result = expression.Match( prepared, new() { StartByteOffset = 4 } );
					AssertSpans( textSpans, TextSpans( text ) );
					AssertSpans( byteSpans, ByteSpans( result ) );
					AssertSpans( byteSpans, ByteSpans( expression.Match( bytes, matchOptions: new() { StartByteOffset = 7, RequireMatchAtStart = true } ) ) );
					if ( !suppress ) {
						Assert.Equal( source, text.Match!.Captures[0].Value );
						Assert.Equal( Utf8.GetBytes( source ), result.Match!.Captures[0].Value.ToArray() );
					}
				}
			}
		}
	}

	[Theory]
	[MemberData( nameof( StrictGrammars ) )]
	public void StrictLettersRemainUnquoted( string name, bool extended ) {
		foreach ( var fold in new[] { false, true } ) {
			var options = new Posix.PosixRegularExpressionOptions { LocaleProfile = Profiles.Get( name ), IgnoreCase = fold };
			foreach ( var letter in Cases.Select( item => item.Letter ).Distinct() ) {
				var result = Internal.Posix.Compiler.CompileLanguageForQualification( "😀\\" + letter, options, extended );
				Assert.Equal( RegularExpressionDiagnosticCode.UnsupportedSyntax, result.Diagnostic?.Code );
				Assert.Equal( 2, result.Diagnostic!.PatternIndex );
				var literal = Internal.Posix.Compiler.CompileLanguageForQualification( letter, options, extended );
				AssertSpans( [[0, letter.Length]], TextSpans( literal.Expression!.Match( letter ) ) );
			}
		}
	}
}
