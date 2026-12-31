using System.Reflection;
using System.Runtime.CompilerServices;
using System.Xml.Linq;

// Match each overload to its own compiler-generated documentation ID.
internal static class PublicDocumentation {
	private const BindingFlags Declared = BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly;

	internal static void Verify( Assembly assembly, Stream stream ) {
		var root = XDocument.Load( stream ).Root;
		if ( root?.Name != "doc" || root.Element( "assembly" )?.Element( "name" )?.Value != assembly.GetName().Name ) {
			throw new InvalidDataException( "The XML documentation belongs to a different assembly." );
		}
		var entries = new Dictionary<string, XElement>( StringComparer.Ordinal );
		foreach ( var member in root.Elements( "members" ).Elements( "member" ) ) {
			var id = (string?)member.Attribute( "name" );
			if ( String.IsNullOrWhiteSpace( id ) || !entries.TryAdd( id, member ) ) {
				throw new InvalidDataException( $"Missing or duplicate XML member ID '{id}'." );
			}
		}
		foreach ( var type in assembly.GetExportedTypes() ) {
			Require( $"T:{type.FullName}" );
			foreach ( var field in type.GetFields( Declared ) ) {
				if ( !field.IsSpecialName ) { Require( $"F:{type.FullName}.{field.Name}" ); }
			}
			foreach ( var property in type.GetProperties( Declared ) ) {
				Require( $"P:{type.FullName}.{property.Name}" );
			}
			foreach ( var method in type.GetMethods( Declared ) ) {
				// Properties have their own entries. Record equality, cloning and
				// deconstruction methods are synthesized by the compiler.
				if ( method.IsSpecialName || method.IsDefined( typeof( CompilerGeneratedAttribute ) ) ) { continue; }
				CheckMethod( method, method.Name );
			}
			var constructors = type.GetConstructors( Declared );
			foreach ( var constructor in constructors ) {
				// An implicit parameterless constructor shares the type's documentation.
				if ( constructors.Length == 1 && constructor.GetParameters().Length == 0 ) { continue; }
				CheckMethod( constructor, "#ctor" );
			}
		}

		XElement Require( string id ) {
			if ( !entries.TryGetValue( id, out var entry ) || String.IsNullOrWhiteSpace( entry.Element( "summary" )?.Value ) ) {
				throw new InvalidDataException( $"Missing XML summary for {id}." );
			}
			return entry;
		}

		void CheckMethod( MethodBase method, string name ) {
			var parameters = method.GetParameters();
			var types = String.Join( ",", parameters.Select( p => ParameterType( p.ParameterType ) ) );
			var signature = parameters.Length == 0 ? String.Empty : $"({types})";
			var id = $"M:{method.DeclaringType!.FullName}.{name}{signature}";
			var entry = Require( id );
			var descriptions = entry.Elements( "param" ).ToArray();
			var documented = descriptions.Select( p => (string?)p.Attribute( "name" ) ).Order( StringComparer.Ordinal );
			if ( descriptions.Any( p => String.IsNullOrWhiteSpace( p.Value ) ) ||
				!documented.SequenceEqual( parameters.Select( p => p.Name ).Order( StringComparer.Ordinal ) ) ) {
				throw new InvalidDataException( $"Incomplete XML parameter descriptions for {id}." );
			}
			if ( method is MethodInfo info && info.ReturnType != typeof( void ) &&
				String.IsNullOrWhiteSpace( entry.Element( "returns" )?.Value ) ) {
				throw new InvalidDataException( $"Missing XML return description for {id}." );
			}
		}
	}

	private static string ParameterType( Type type ) {
		if ( !type.IsGenericType ) { return type.FullName!; }
		var name = type.GetGenericTypeDefinition().FullName!;
		var arguments = String.Join( ",", type.GetGenericArguments().Select( ParameterType ) );
		return String.Concat( name.AsSpan( 0, name.IndexOf( '`' ) ), "{", arguments, "}" );
	}
}
