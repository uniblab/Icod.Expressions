using System.Text;

namespace Icod.Expressions.Internal.Locales.Collation;

// A scalar or declared sequence. Name is the exact accepted sequence, never
// the localedef source identifier. PrimaryClass is scoped to one data table.
internal sealed class CollatingElement {
	private readonly Rune[] scalars;

	internal CollatingElement( Rune[] scalars, int order, int primaryClass, byte rule ) {
		if ( scalars.Length is < 1 or > 3 || order < 0 || primaryClass < 0 ) { throw new ArgumentException( "Invalid collating element." ); }
		this.scalars = (Rune[])scalars.Clone();
		Name = String.Concat( scalars.Select( scalar => scalar.ToString() ) );
		Order = order;
		PrimaryClass = primaryClass;
		Rule = rule;
	}

	internal string Name { get; }
	internal ReadOnlySpan<Rune> Scalars => scalars;
	internal int Order { get; }
	internal int PrimaryClass { get; }
	internal byte Rule { get; }
	internal CollationWeight Weight => new( Order, PrimaryClass, Rule );
}
