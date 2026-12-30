namespace Icod.Expressions.Internal.Locales.Collation;

// Value-only metadata for a declared element. Scalar entries do not retain
// a name, Rune array or element object for every code point.
internal readonly record struct CollationWeight( int Order, int PrimaryClass, byte Rule );
