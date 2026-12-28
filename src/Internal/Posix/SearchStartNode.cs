using Icod.Expressions.Internal.Matching;

namespace Icod.Expressions.Internal.Posix;

// Capture and shortest-match decorators already charge their root entry.
// Other bounded POSIX searches must also charge each initial candidate state.
internal sealed class SearchStartNode( RegexNode expression ) : RegexNode {
	internal override IEnumerable<RegexMatchState> Match( RegexMatchContext context, RegexMatchState state ) {
		context.RegisterState();
		return expression.Match( context, state );
	}
}
