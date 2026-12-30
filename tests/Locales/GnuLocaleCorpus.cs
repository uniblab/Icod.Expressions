using System.Globalization;
using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Gnu;
using Icod.Expressions.Locales;
using Icod.Expressions.Tests.Gnu;
using Xunit;

namespace Icod.Expressions.Tests.Locales;

internal static class GnuLocaleCorpus {
	internal const string Rejected = "E:REG_ECOLLATE";
	internal static readonly Encoding Utf8 = new UTF8Encoding( false, true );
	internal static readonly string[] Syntaxes = GnuCanonicalProfileTests.ProfileNames().Select( row => (string)row[0] ).ToArray();
	internal static readonly string[] Languages = ["en_US", "de_DE", "tr_TR", "cs_CZ"];
	internal static readonly string[] Utf8Locales = ["C", .. Languages];

	internal sealed record Native( string Glibc, string GlibcNoSub, string Included, string IncludedNoSub );

	internal static IEnumerable<string[]> Rows( string name ) {
		using var stream = typeof( GnuLocaleCorpus ).Assembly.GetManifestResourceStream( name )!;
		using var reader = new StreamReader( stream, Utf8 );
		reader.ReadLine();
		while ( reader.ReadLine() is { } line ) { yield return line.Split( '\t' ); }
	}

	private static string[] Expand( string field, string[] names ) {
		if ( field == "*" ) { return names; }
		var except = field.StartsWith( '!' );
		var list = (except ? field[1..] : field).Split( ',' );
		if ( list.Except( names ).Any() ) { throw new InvalidDataException( field ); }
		return except ? names.Except( list ).ToArray() : list;
	}

	internal static Dictionary<(string Id, string Syntax, string Language), Native> ReadResults( string name, string cUtf8 ) {
		var results = new Dictionary<(string, string, string), Native>();
		// A wildcard in the original fixtures covers only the four language locales.
		string[] cLocale = ["C"];
		foreach ( var row in Rows( name ) ) { Add( row, Languages ); }
		foreach ( var row in Rows( cUtf8 ) ) {
			var native = Add( row, cLocale );
			Assert.Equal( "C", row[2] );
			Assert.Equal( native.Glibc, native.Included );
			Assert.Equal( native.GlibcNoSub, native.IncludedNoSub );
		}
		return results;

		Native Add( string[] row, string[] locales ) {
			if ( row.Length != 7 ) { throw new InvalidDataException( row[0] ); }
			var native = new Native( row[3], row[4], row[5], row[6] );
			foreach ( var syntax in Expand( row[1], Syntaxes ) ) {
				foreach ( var language in Expand( row[2], locales ) ) {
					results.Add( (row[0], syntax, language), native );
				}
			}
			return native;
		}
	}

	// Parentheses, braces and bars in the corpus denote operators. Under
	// limited profiles the corresponding literal controls are intentional.
	internal static string Spell( string pattern, GnuRegexOptions options ) {
		if ( !options.BareGroupParentheses ) { pattern = pattern.Replace( "(", @"\(" ).Replace( ")", @"\)" ); }
		if ( options.RecognizeIntervals && !options.BareIntervalBraces ) { pattern = pattern.Replace( "{", @"\{" ).Replace( "}", @"\}" ); }
		return options.BareAlternationBar ? pattern : pattern.Replace( "|", @"\|" );
	}

	internal static ICompiledRegularExpression? Compile( string pattern, Profile profile, GnuRegexOptions options, bool rejected ) {
		var result = GnuRegularExpressionProvider.ForLocale( profile ).Compile( Spell( pattern, options ), options );
		if ( rejected ) {
			Assert.Equal( RegularExpressionDiagnosticCode.UnsupportedCollatingElement, result.Diagnostic!.Code );
			return null;
		}
		Assert.True( result.IsSuccess, $"{pattern} failed with {result.Diagnostic}." );
		return result.Expression!;
	}

	internal static int[][] Parse( string result ) {
		if ( result == "N" ) { return []; }
		Assert.StartsWith( "M:", result );
		return result[2..].Split( ';' ).Select( span => span.Split( ',' )
			.Select( value => int.Parse( value, CultureInfo.InvariantCulture ) ).ToArray() ).ToArray();
	}
}
