using Icod.Expressions.Internal.Matching;

namespace Icod.Expressions.Internal.Gnu;

internal sealed partial class IntervalTail {
	internal sealed partial class Search {
		private readonly record struct Cursor( Step Step, int Position );
		private readonly record struct Report( RegexMatchState State, bool AtCycle );
		private sealed class ReferenceEnd( bool hasFollowing ) {
			internal readonly HashSet<int> FirstStarts = [];
			internal readonly HashSet<int>? SecondStarts = hasFollowing ? [] : null;
			internal bool HasCycle;
			internal bool Replayed;
			internal Report? Report;
			internal RegexMatchState? Preferred;
			internal HashSet<RegexMatchState>? Targets;
		}

		private readonly Dictionary<int, ReferenceEnd> accepted = [];
		internal void ObserveExit( int start, int end, bool cycle ) {
			if ( !accepted.TryGetValue( end, out var item ) ) { accepted.Add( end, item = new( false ) ); }
			item.FirstStarts.Add( start );
			item.HasCycle |= cycle;
		}

		// Resolve the report only when a later capture or the selected match
		// needs it. Replaying every possible end of a long run is quadratic.
		internal IEnumerable<RegexMatchState> ReportResults( RegexMatchContext context, IEnumerable<RegexMatchState> matches, RegexNode continuation ) {
			var results = matches.ToList();
			RegisterGraph? graph = null;
			foreach ( var result in results ) {
				context.CancellationToken.ThrowIfCancellationRequested();
				var end = accepted[result.Position];
				var outer = result.Captures[program.group.CaptureNumber - 1];
				var empty = outer is { } span && span.Start == span.End;
				if ( !end.HasCycle && !empty && continuation == reference ) {
					yield return result;
					continue;
				}
				yield return result.WithIntervalRegisters( IntervalRegisters.Deferred( result, Select ) );
				(RegexCaptureSpan?[] Spans, bool Cycle) Select() {
					if ( !end.Replayed ) {
						graph ??= new( program, context, entries, accepted.Keys.Max() );
						var viable = graph.Prune( context, end.FirstStarts );
						end.Report = SelectRegisters( context, graph, viable, null, result.Position, null, null, continuation );
						end.Replayed = true;
					}
					return end.Report is { } report ? (report.State.ReportedCaptures, report.AtCycle) : (result.ReportedCaptures, result.IntervalRegisters is not null);
				}
			}
		}

		// A reference can be empty or consuming. Collect its viable starts for each
		// endpoint, including following references and the branch suffix.
		internal IEnumerable<RegexMatchState> SelectReferenceResults( RegexMatchContext context, IEnumerable<RegexMatchState> firstMatches, RegexNode? following ) {
			var ends = new Dictionary<int, ReferenceEnd>();
			var results = new List<RegexMatchState>();
			var recognized = new HashSet<RegexMatchState>( RegexMatchStateComparer.Instance );
			var suffix = following is SequenceRegexNode sequence && sequence.Nodes.Any( node => node is BackReferenceRegexNode ) ? sequence : null;
			var starts = suffix is null ? null : new List<(RegexMatchState State, int Start)>();
			var group = reference.CaptureNumber;
			var last = 0;
			foreach ( var first in firstMatches ) {
				context.CancellationToken.ThrowIfCancellationRequested();
				var cycle = first.IntervalRegisters?.GetReferences( group ) is not null;
				var capture = first.Captures[group - 1]!.Value;
				var start = cycle ? first.Position : first.Position - ( capture.End - capture.Start );
				starts?.Add( (first, start) );
				if ( following is null ) {
					Collect( first );
				} else {
					foreach ( var result in following.Match( context, first ) ) { Collect( result ); }
				}
				void Collect( RegexMatchState result ) {
					if ( !ends.TryGetValue( result.Position, out var end ) ) { ends.Add( result.Position, end = new( following is not null ) ); }
					end.FirstStarts.Add( start );
					end.SecondStarts?.Add( first.Position );
					end.HasCycle |= cycle;
					if ( ( suffix is not null || program.hasAlternation ) && !cycle ) {
						end.Targets ??= new( RegexMatchStateComparer.Instance );
						if ( end.Targets.Add( first.WithPosition( start ) ) ) { context.RegisterState(); }
					}
					if ( recognized.Add( result ) ) { results.Add( result ); }
					last = Math.Max( last, result.Position );
				}
			}
			if ( suffix is not null && ends.Count != 0 ) {
				var continuation = new SuffixGraph( context, suffix.Nodes, starts!.Select( item => item.State ) );
				foreach ( var (position, end) in ends ) {
					var viable = continuation.FindStarts( context, position );
					foreach ( var start in viable ) {
						if ( end.SecondStarts!.Add( start ) ) { context.RegisterState(); }
					}
					foreach ( var (state, start) in starts! ) {
						context.CancellationToken.ThrowIfCancellationRequested();
						if ( !viable.Contains( state.Position ) ) { continue; }
						end.FirstStarts.Add( start );
						end.SecondStarts!.Add( state.Position );
						end.HasCycle |= state.IntervalRegisters?.GetReferences( group ) is not null;
					}
				}
			}
			RegisterGraph? graph = null;
			EntryGraph? entryGraph = null;
			foreach ( var result in results ) {
				context.CancellationToken.ThrowIfCancellationRequested();
				var end = ends[result.Position];
				if ( end.HasCycle || suffix is not null || program.hasAlternation ) {
					if ( !end.Replayed ) {
						graph ??= new( program, context, entries, last );
						var viable = graph.Prune( context, end.FirstStarts );
						HashSet<RegexMatchState>? eligible = null;
						if ( !end.HasCycle ) {
							entryGraph ??= new( program, context, entries, last );
							eligible = entryGraph.FindEntries( context, end.Targets! );
						}
						end.Report = SelectRegisters( context, graph, viable, end.SecondStarts, result.Position, following, eligible );
						end.Replayed = true;
						if ( end.Report is { AtCycle: false } consumed && recognized.TryGetValue( consumed.State, out var preferred ) ) {
							end.Preferred = preferred;
							yield return preferred;
						}
					}
					if ( end.Report is { } report && ( report.AtCycle || end.Preferred is null ) ) {
						// Keep the structural captures of this successful path for any later suffix.
						yield return result.WithIntervalRegisters( IntervalRegisters.WithReportedCaptures( result, report.State ) );
						continue;
					}
				}
				if ( !ReferenceEquals( result, end.Preferred ) ) { yield return result; }
			}
		}

		// Native pruning combines transitions at each node/position before the
		// register walk checks the captures of one path. Keep those transitions
		// across all entries to a suffix containing later backreferences.
		private sealed class SuffixGraph {
			private readonly List<Dictionary<int, HashSet<int>>> previous = [];
			private readonly Dictionary<int, HashSet<int>>? leadingLoop;

			internal SuffixGraph( RegexMatchContext context, IReadOnlyList<RegexNode> nodes, IEnumerable<RegexMatchState> starts ) {
				var current = starts.Distinct( RegexMatchStateComparer.Instance ).ToList();
				foreach ( var node in nodes ) {
					context.CancellationToken.ThrowIfCancellationRequested();
					var edges = new Dictionary<int, HashSet<int>>();
					previous.Add( edges );
					var next = new HashSet<RegexMatchState>( RegexMatchStateComparer.Instance );
					foreach ( var state in current ) {
						context.CancellationToken.ThrowIfCancellationRequested();
						foreach ( var result in node.Match( context, state ) ) {
							if ( !edges.TryGetValue( result.Position, out var sources ) ) { edges.Add( result.Position, sources = [] ); }
							if ( sources.Add( state.Position ) ) { context.RegisterState(); }
							next.Add( result );
						}
					}
					current = next.ToList();
					if ( previous.Count == 1 && node is RepeatRegexNode { Minimum: 0, Maximum: null } repeat ) {
						leadingLoop = [];
						foreach ( var state in current ) {
							context.CancellationToken.ThrowIfCancellationRequested();
							foreach ( var result in repeat.Expression.Match( context, state ) ) {
								if ( !edges.ContainsKey( result.Position ) || result.Position == state.Position ) { continue; }
								if ( !leadingLoop.TryGetValue( result.Position, out var sources ) ) { leadingLoop.Add( result.Position, sources = [] ); }
								if ( sources.Add( state.Position ) ) { context.RegisterState(); }
							}
						}
					}
				}
			}

			internal HashSet<int> FindStarts( RegexMatchContext context, int end ) {
				var positions = new HashSet<int> { end };
				for ( var i = previous.Count - 1; i >= 0; i-- ) {
					if ( i == 0 && leadingLoop is not null ) {
						var pending = new Stack<int>( positions );
						while ( pending.TryPop( out var position ) ) {
							context.CancellationToken.ThrowIfCancellationRequested();
							if ( !leadingLoop.TryGetValue( position, out var sources ) ) { continue; }
							foreach ( var source in sources ) {
								if ( positions.Add( source ) ) {
									context.RegisterState();
									pending.Push( source );
								}
							}
						}
						return positions;
					}
					var starts = new HashSet<int>();
					foreach ( var position in positions ) {
						context.CancellationToken.ThrowIfCancellationRequested();
						if ( !previous[i].TryGetValue( position, out var sources ) ) { continue; }
						foreach ( var source in sources ) {
							if ( starts.Add( source ) ) { context.RegisterState(); }
						}
					}
					positions = starts;
				}
				return positions;
			}
		}

		// A consuming reference can keep the tail viable while ruling out a
		// required copy's close. Retain only entries reaching an accepted close
		// with the same captures before walking the tail's public registers.
		private sealed class EntryGraph {
			private readonly Dictionary<RegexMatchState, HashSet<RegexMatchState>> previous = new( RegexMatchStateComparer.Instance );

			internal EntryGraph( IntervalTail program, RegexMatchContext context, List<RegexMatchState> entries, int last ) {
				var pending = new Queue<RegexMatchState>();
				var seen = new HashSet<RegexMatchState>( RegexMatchStateComparer.Instance );
				foreach ( var entry in entries ) { Add( entry ); }
				while ( pending.TryDequeue( out var state ) ) {
					context.CancellationToken.ThrowIfCancellationRequested();
					foreach ( var next in program.group.Match( context, state ) ) {
						if ( next.Position <= state.Position || next.Position > last ) { continue; }
						if ( !previous.TryGetValue( next, out var sources ) ) { previous.Add( next, sources = new( RegexMatchStateComparer.Instance ) ); }
						if ( sources.Add( state ) ) { context.RegisterState(); }
						Add( next );
					}
				}
				void Add( RegexMatchState state ) {
					context.CancellationToken.ThrowIfCancellationRequested();
					if ( state.Position <= last && seen.Add( state ) ) {
						context.RegisterState();
						pending.Enqueue( state );
					}
				}
			}

			internal HashSet<RegexMatchState> FindEntries( RegexMatchContext context, HashSet<RegexMatchState> targets ) {
				var viable = new HashSet<RegexMatchState>( targets, RegexMatchStateComparer.Instance );
				var pending = new Stack<RegexMatchState>( targets );
				while ( pending.TryPop( out var state ) ) {
					context.CancellationToken.ThrowIfCancellationRequested();
					if ( !previous.TryGetValue( state, out var sources ) ) { continue; }
					foreach ( var source in sources ) {
						if ( viable.Add( source ) ) {
							context.RegisterState();
							pending.Push( source );
						}
					}
				}
				return viable;
			}
		}

		// Gnulib prunes node/position pairs for the selected end before walking its registers.
		// The atoms in this program have a single successor independent of the registers.
		private sealed class RegisterGraph {
			private readonly Step exit;
			private readonly Dictionary<Cursor, List<Cursor>> previous = [];
			private readonly Dictionary<Cursor, Cursor> atoms = [];

			internal RegisterGraph( IntervalTail program, RegexMatchContext context, List<RegexMatchState> entries, int last ) {
				exit = program.exit;
				var pending = new Queue<Cursor>();
				foreach ( var entry in entries ) {
					context.CancellationToken.ThrowIfCancellationRequested();
					if ( entry.Position <= last ) { Add( new( program.loop, entry.Position ) ); }
				}
				while ( pending.TryDequeue( out var cursor ) ) {
					context.RegisterState();
					var step = cursor.Step;
					if ( step.Operation == Operation.Atom ) {
						foreach ( var match in step.Atom!.Match( context, entries[0].WithPosition( cursor.Position ) ) ) {
							if ( match.Position > last ) { continue; }
							var destination = new Cursor( step.Next!, match.Position );
							atoms.Add( cursor, destination );
							Connect( destination );
						}
					} else {
						if ( step.Next is not null ) { Connect( new( step.Next, cursor.Position ) ); }
						if ( step.Alternative is not null ) { Connect( new( step.Alternative, cursor.Position ) ); }
					}
					void Connect( Cursor destination ) {
						Add( destination );
						previous[destination].Add( cursor );
					}
				}
				void Add( Cursor cursor ) {
					if ( previous.ContainsKey( cursor ) ) { return; }
					previous.Add( cursor, [] );
					pending.Enqueue( cursor );
				}
			}

			internal bool Advance( Path current, HashSet<Cursor> viable, Stack<Path> saved, out Path next ) {
				var (step, state, open, visited) = current;
				var position = state.Position;
				next = default;
				if ( step.Operation == Operation.Atom ) {
					if ( !atoms.TryGetValue( new( step, position ), out var destination ) || !viable.Contains( destination ) ) { return false; }
					next = new( destination.Step, state.WithPosition( destination.Position ), open, destination.Position == position ? new( step, visited ) : null );
					return true;
				}
				visited = new( step, visited );
				var first = step.Next!;
				if ( step.Alternative is { } alternative && viable.Contains( new( alternative, position ) ) ) {
					if ( !viable.Contains( new( first, position ) ) || Visit.Contains( visited, first ) ) {
						first = alternative;
					} else {
						saved.Push( new( alternative, state, open, visited ) );
					}
				}
				next = new( first, state, open, visited );
				return viable.Contains( new( first, position ) );
			}

			internal HashSet<Cursor> Prune( RegexMatchContext context, HashSet<int> starts ) {
				var viable = new HashSet<Cursor>();
				var pending = new Stack<Cursor>();
				foreach ( var start in starts ) { Add( new( exit, start ) ); }
				while ( pending.TryPop( out var cursor ) ) {
					context.RegisterState();
					if ( previous.TryGetValue( cursor, out var sources ) ) {
						foreach ( var source in sources ) { Add( source ); }
					}
				}
				return viable;
				void Add( Cursor cursor ) {
					context.CancellationToken.ThrowIfCancellationRequested();
					if ( viable.Add( cursor ) ) { pending.Push( cursor ); }
				}
			}
		}

		private Report? SelectRegisters( RegexMatchContext context, RegisterGraph graph, HashSet<Cursor> viable, HashSet<int>? seconds, int end, RegexNode? following, HashSet<RegexMatchState>? eligible, RegexNode? continuation = null ) {
			foreach ( var entry in entries ) {
				context.CancellationToken.ThrowIfCancellationRequested();
				if ( eligible is not null && !eligible.Contains( entry ) || !viable.Contains( new( program.loop, entry.Position ) ) ) { continue; }
				var saved = new Stack<Path>();
				var initial = entryRegisters is not null && entryRegisters.TryGetValue( entry, out var registers ) ? registers : entry;
				var path = new Path( program.loop, initial, null, null );
				while ( true ) {
					context.RegisterState();
					var (step, state, open, visited) = path;
					UpdateGroup( step, ref state, ref open );
					if ( Visit.Contains( visited, step ) ) {
						if ( open is null ) { return new( state, true ); }
						// An open epsilon cycle resumes the saved transition directly.
						// Its destination receives the next register update.
						if ( !saved.TryPop( out path ) ) { break; }
						(step, state, open, visited) = path;
					}
					if ( step.Operation == Operation.Reference ) {
						foreach ( var first in ( continuation ?? reference ).Match( context, state ) ) {
							if ( following is null ) {
								if ( first.Position == end ) { return new( first, false ); }
							} else if ( seconds!.Contains( first.Position ) ) {
								foreach ( var second in following.Match( context, first ) ) {
									if ( second.Position == end ) { return new( second, false ); }
								}
							}
						}
					} else if ( graph.Advance( new( step, state, open, visited ), viable, saved, out path ) ) {
						continue;
					}
					if ( !saved.TryPop( out path ) ) { break; }
				}
			}
			return null;
		}
	}
}
