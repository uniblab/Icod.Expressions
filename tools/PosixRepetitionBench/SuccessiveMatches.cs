using System.Text;
using Icod.CommandFramework.RegularExpressions;
using Icod.Expressions.Ere;

namespace PosixRepetitionBench;

internal static class SuccessiveMatches {
	internal static void Run() {
		var expression = Provider.Default.Compile( "a" ).Expression!;
		Console.WriteLine( "runtime,matches,input,preparation_bytes,search_bytes" );
		foreach ( var length in new[] { 32, 500, 1_000, 2_000, 4_000 } ) {
			var source = new string( 'a', length );
			var bytes = Encoding.UTF8.GetBytes( source );
			var before = GC.GetAllocatedBytesForCurrentThread();
			var text = RegularExpressionPreparedStringInput.Prepare( source );
			var textCost = GC.GetAllocatedBytesForCurrentThread() - before;
			before = GC.GetAllocatedBytesForCurrentThread();
			var utf8 = RegularExpressionPreparedByteInput.Prepare( bytes );
			var byteCost = GC.GetAllocatedBytesForCurrentThread() - before;

			Measure( "string", 0, start => expression.Match( source, new() { StartIndex = start } ).Match?.Index );
			Measure( "prepared-string", textCost, start => expression.Match( text, new() { StartIndex = start } ).Match?.Index );
			Measure( "prepared-utf8", byteCost, start => expression.Match( utf8, new() { StartByteOffset = start } ).Match?.ByteIndex );

			void Measure( string kind, long preparation, Func<int, int?> matchAt ) {
				var initial = GC.GetAllocatedBytesForCurrentThread();
				for ( var start = 0; start < length; start++ ) {
					if ( matchAt( start ) != start ) { throw new InvalidOperationException( "Unexpected match position." ); }
				}
				var allocated = GC.GetAllocatedBytesForCurrentThread() - initial;
				if ( length != 32 ) {
					Console.WriteLine( String.Join( ",", Environment.Version, length, kind, preparation, allocated ) );
				}
			}
		}
	}
}
