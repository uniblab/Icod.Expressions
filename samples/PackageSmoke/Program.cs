using System.Text;
using System.Text.Json;
using Icod.Expressions.PackageSmoke;

using Icod.CommandFramework.RegularExpressions;
using Icod.CommandFramework.Text;

if ( typeof( GnuExtendedRegularExpressionProvider ).Assembly.GetName().Name != "Icod.Expressions" ) {
	throw new InvalidOperationException( "The package consumer loaded the wrong assembly." );
}

var provider = new GnuExtendedRegularExpressionProvider( PosixCLocaleRegularExpressionCharacterClassProvider.Instance );
var expression = provider.Compile( "(a|aa)" );
if ( !expression.IsSuccess ) {
	throw new InvalidOperationException( $"Compile failed: {expression.Diagnostic?.Code}" );
}

var text = expression.Expression!.Match( "zaa" );
if ( !text.IsSuccess || !text.IsMatch || text.Match!.Index != 1 || text.Match.Length != 2 || text.Match.Value != "aa" ) {
	throw new InvalidOperationException( "String leftmost-longest matching failed." );
}

var bytes = provider.Compile( "a+" ).Expression!.Match(
	Encoding.ASCII.GetBytes( "xxaaa" ),
	new RegularExpressionInputOptions { DecodingMode = TextDecodingMode.Bytes }
);
if ( !bytes.IsSuccess || !bytes.IsMatch || bytes.Match!.ByteIndex != 2 || bytes.Match.ByteLength != 3 ) {
	throw new InvalidOperationException( "Authoritative byte offsets failed." );
}

var pcreCases = 0;
foreach ( var item in PcreSmokeCases.All ) {
	var actual = PcreSmoke.Run( item );
	if ( actual != item.Expected ) {
		throw new InvalidOperationException( $"PCRE package case {item.Id}: expected {item.Expected}, actual {actual}." );
	}
	pcreCases++;
}
PcreSmoke.VerifyObservedView();
var pcreCancellations = 0;
foreach ( var compile in new[] { true, false } ) {
	try {
		PcreSmoke.VerifyCancellation( compile );
		throw new InvalidOperationException( "PCRE cancellation did not propagate." );
	} catch ( OperationCanceledException ) {
		pcreCancellations++;
	}
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-package-smoke", cases = pcreCases, view = 1, cancellation = pcreCancellations, failed = 0 } ) );

var pcreWordCases = 0;
foreach ( var item in PcreWordSmokeCases.All ) {
	var actual = PcreWordSmoke.Run( item );
	if ( actual != item.Expected ) {
		throw new InvalidOperationException( $"PCRE word package case {item.Id}: expected {item.Expected}, actual {actual}." );
	}
	pcreWordCases++;
}
var pcreWordCancellations = 0;
foreach ( var utf in new[] { false, true } ) {
	PcreWordSmoke.VerifyObservedView( utf );
	PcreWordSmoke.VerifyReuse( utf );
	foreach ( var compile in new[] { false, true } ) {
		try {
			PcreWordSmoke.VerifyCancellation( utf, compile );
			throw new InvalidOperationException( "Word cancellation did not propagate." );
		} catch ( OperationCanceledException ) {
			pcreWordCancellations++;
		}
	}
	PcreWordSmoke.VerifyInterruptedMatch( utf );
	pcreWordCancellations++;
}
Console.WriteLine( JsonSerializer.Serialize( new {
	kind = "pcre-word-package-smoke", cases = pcreWordCases, view = 2, cancellation = pcreWordCancellations, reuse = 2, failed = 0
} ) );

foreach ( var item in PcreLiteralPartialSmoke.All ) {
	var actual = PcreLiteralPartialSmoke.Run( item );
	if ( actual != item.Expected ) { throw new InvalidOperationException( $"Literal partial package case {item.Id}: {actual}, expected {item.Expected}." ); }
}
foreach ( var profile in Enumerable.Range( 0, 4 ) ) { PcreLiteralPartialSmoke.VerifyCancellationAndReuse( profile ); }
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-literal-partial-package-smoke", cases = PcreLiteralPartialSmoke.All.Count, view = 4, cancellation = 8, reuse = 4, failed = 0 } ) );

foreach ( var item in PcreRegexPartialSmoke.All ) {
	var actual = PcreRegexPartialSmoke.Run( item );
	if ( actual != item.Expected ) { throw new InvalidOperationException( $"Regex partial package case {item.Id}: {actual}, expected {item.Expected}." ); }
}
foreach ( var profile in Enumerable.Range( 0, 4 ) ) { PcreRegexPartialSmoke.VerifyCancellationAndReuse( profile ); }
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-regex-partial-package-smoke", cases = PcreRegexPartialSmoke.All.Count, view = 4, cancellation = 8, reuse = 4, failed = 0 } ) );

foreach ( var item in PcreAtomRepeatPartialSmoke.All ) {
	var actual = PcreAtomRepeatPartialSmoke.Run( item );
	if ( actual != item.Expected ) { throw new InvalidOperationException( $"Atom/repeat partial package case {item.Id}: {actual}, expected {item.Expected}." ); }
}
foreach ( var profile in Enumerable.Range( 0, 4 ) ) { PcreAtomRepeatPartialSmoke.VerifyCancellationAndReuse( profile ); }
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-atom-repeat-partial-package-smoke", cases = PcreAtomRepeatPartialSmoke.All.Count, view = 4, cancellation = 8, reuse = 4, failed = 0 } ) );

foreach ( var item in PcreAtomicClusterPartialSmoke.All ) {
	var actual = PcreAtomicClusterPartialSmoke.Run( item );
	if ( actual != item.Expected ) { throw new InvalidOperationException( $"Atomic/cluster partial package case {item.Id}: {actual}, expected {item.Expected}." ); }
}
foreach ( var profile in Enumerable.Range( 0, 4 ) ) { PcreAtomicClusterPartialSmoke.VerifyCancellationAndReuse( profile ); }
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-atomic-cluster-partial-package-smoke", cases = PcreAtomicClusterPartialSmoke.All.Count, view = 4, cancellation = 8, reuse = 4, failed = 0 } ) );

foreach ( var item in PcreAnchorBoundaryPartialSmoke.All ) {
	var actual = PcreAnchorBoundaryPartialSmoke.Run( item );
	if ( actual != item.Expected ) { throw new InvalidOperationException( $"Anchor/boundary partial package case {item.Id}: {actual}, expected {item.Expected}." ); }
}
foreach ( var profile in Enumerable.Range( 0, 4 ) ) { PcreAnchorBoundaryPartialSmoke.VerifyCancellationAndReuse( profile ); }
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-anchor-boundary-partial-package-smoke", cases = PcreAnchorBoundaryPartialSmoke.All.Count, view = 4, cancellation = 8, reuse = 4, failed = 0 } ) );

foreach ( var item in PcreAssertionPartialSmoke.All ) {
	var actual = PcreAssertionPartialSmoke.Run( item );
	if ( actual != item.Expected ) { throw new InvalidOperationException( $"Assertion partial package case {item.Id}: {actual}, expected {item.Expected}." ); }
}
foreach ( var profile in Enumerable.Range( 0, 4 ) ) { PcreAssertionPartialSmoke.VerifyCancellationAndReuse( profile ); }
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-assertion-partial-package-smoke", cases = PcreAssertionPartialSmoke.All.Count, view = 4, cancellation = 8, reuse = 4, failed = 0 } ) );

foreach ( var item in PcreWiderAssertionPartialSmoke.All ) {
	var actual = PcreWiderAssertionPartialSmoke.Run( item );
	if ( actual != item.Expected ) { throw new InvalidOperationException( $"Wider assertion partial package case {item.Id}: {actual}, expected {item.Expected}." ); }
}
foreach ( var profile in Enumerable.Range( 0, 4 ) ) { PcreWiderAssertionPartialSmoke.VerifyCancellationAndReuse( profile ); }
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-wider-assertion-partial-package-smoke", cases = PcreWiderAssertionPartialSmoke.All.Count, view = 4, cancellation = 8, reuse = 4, failed = 0 } ) );

foreach ( var item in PcreReferenceCallPartialSmoke.All ) {
	var actual = PcreReferenceCallPartialSmoke.Run( item );
	if ( actual != item.Expected ) { throw new InvalidOperationException( $"Reference/call partial package case {item.Id}: {actual}, expected {item.Expected}." ); }
}
foreach ( var profile in Enumerable.Range( 0, 4 ) ) { PcreReferenceCallPartialSmoke.VerifyCancellationAndReuse( profile ); }
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-reference-call-partial-package-smoke", cases = PcreReferenceCallPartialSmoke.All.Count, view = 4, cancellation = 8, reuse = 4, failed = 0 } ) );

foreach ( var item in PcreConditionPartialSmoke.All ) {
	var actual = PcreConditionPartialSmoke.Run( item );
	if ( actual != item.Expected ) { throw new InvalidOperationException( $"Condition partial package case {item.Id}: {actual}, expected {item.Expected}." ); }
}
foreach ( var profile in Enumerable.Range( 0, 4 ) ) { PcreConditionPartialSmoke.VerifyCancellationAndReuse( profile ); }
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-condition-partial-package-smoke", cases = PcreConditionPartialSmoke.All.Count, view = 4, cancellation = 8, reuse = 4, failed = 0 } ) );

foreach ( var item in PcreCutMarkPartialSmoke.All ) {
	var actual = PcreCutMarkPartialSmoke.Run( item );
	if ( actual != item.Expected ) { throw new InvalidOperationException( $"Cut/mark partial package case {item.Id}: {actual}, expected {item.Expected}." ); }
}
foreach ( var profile in Enumerable.Range( 0, 4 ) ) { PcreCutMarkPartialSmoke.VerifyCancellationAndReuse( profile ); }
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-cut-mark-partial-package-smoke", cases = PcreCutMarkPartialSmoke.All.Count, view = 4, cancellation = 8, reuse = 4, failed = 0 } ) );

foreach ( var item in PcreTerminalScriptPartialSmoke.All ) {
	var actual = PcreTerminalScriptPartialSmoke.Run( item );
	if ( actual != item.Expected ) { throw new InvalidOperationException( $"Terminal/script partial package case {item.Id}: {actual}, expected {item.Expected}." ); }
}
foreach ( var profile in Enumerable.Range( 0, 4 ) ) { PcreTerminalScriptPartialSmoke.VerifyCancellationAndReuse( profile ); }
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-terminal-script-partial-package-smoke", cases = PcreTerminalScriptPartialSmoke.All.Count, view = 4, cancellation = 8, reuse = 4, failed = 0 } ) );

var pcreAllocationProfiles = PcreAllocationCases.All.Select( PcreAllocationConsumer.Run ).ToArray();
Console.WriteLine( JsonSerializer.Serialize( new {
	kind = "pcre-allocation-smoke", passed = pcreAllocationProfiles.Length, failed = 0,
	profiles = pcreAllocationProfiles.Select( profile => new {
		name = profile.Name, smallInputBytes = profile.SmallInputBytes, largeInputBytes = profile.LargeInputBytes,
		iterations = profile.Metrics.Iterations, smallAllocatedBytes = profile.Metrics.SmallAllocatedBytes,
		largeAllocatedBytes = profile.Metrics.LargeAllocatedBytes, allowanceBytesPerCall = PcreAllocationCases.FixedAllowance
	} )
} ) );

var pcreFragmentProfiles = PcreFragmentAllocationCases.All.Select( profile => PcreFragmentAllocationConsumer.Run( profile ) ).ToArray();
Console.WriteLine( JsonSerializer.Serialize( new {
	kind = "pcre-fragment-allocation-smoke", passed = pcreFragmentProfiles.Length, failed = 0,
	profiles = pcreFragmentProfiles.Select( profile => new {
		name = profile.Name, smallInputBytes = profile.SmallInputBytes, largeInputBytes = profile.LargeInputBytes,
		iterations = profile.Metrics.Iterations, smallAllocatedBytes = profile.Metrics.SmallAllocatedBytes,
		largeAllocatedBytes = profile.Metrics.LargeAllocatedBytes, allowanceBytesPerCall = PcreAllocationCases.FixedAllowance
	} )
} ) );

var pcreCaptureInfoCases = 0;
foreach ( var item in PcreCaptureInfoCases.All ) {
	var actual = PcreCaptureInfoConsumer.Run( item );
	if ( actual != new PcreCaptureInfoProtocol( item.CaptureCount, item.Names, item.Captures ) ) {
		throw new InvalidOperationException( $"PCRE capture metadata case {item.Id} changed." );
	}
	pcreCaptureInfoCases++;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-capture-info-smoke", cases = pcreCaptureInfoCases, failed = 0 } ) );

var pcreNamedCaptureCases = 0;
foreach ( var item in PcreNamedCaptureCases.All ) {
	if ( PcreNamedCaptureConsumer.Run( item ) != new PcreNamedCaptureProtocol( item.Kind, item.Span, item.Value ) ) {
		throw new InvalidOperationException( $"PCRE named capture result {item.Id} changed." );
	}
	pcreNamedCaptureCases++;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-named-capture-smoke", cases = pcreNamedCaptureCases, failed = 0 } ) );

var pcrePolicyCases = 0;
foreach ( var item in PcreMatchPolicyCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE per-call policy definition {item.Id} changed." );
	}
	pcrePolicyCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-match-policy-smoke", patterns = PcreMatchPolicyCases.All.Count, cases = pcrePolicyCases, failed = 0 } ) );

var pcreCommitFragmentCases = 0;
foreach ( var item in PcreCommitFragmentCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE COMMIT fragment definition {item.Id} changed." );
	}
	pcreCommitFragmentCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-commit-fragment-smoke", patterns = PcreCommitFragmentCases.All.Count, cases = pcreCommitFragmentCases, failed = 0 } ) );

var pcreFragmentCaretCases = 0;
foreach ( var item in PcreFragmentCaretCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE fragment caret definition {item.Id} changed." );
	}
	pcreFragmentCaretCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-fragment-caret-smoke", patterns = PcreFragmentCaretCases.All.Count, cases = pcreFragmentCaretCases, failed = 0 } ) );

var pcreOptionalRewindCases = 0;
foreach ( var item in PcreOptionalRewindCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE optional rewind definition {item.Id} changed." );
	}
	pcreOptionalRewindCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-optional-rewind-smoke", patterns = PcreOptionalRewindCases.All.Count, cases = pcreOptionalRewindCases, failed = 0 } ) );

var pcreInterpretedBoundaryCases = 0;
foreach ( var item in PcreInterpretedBoundaryCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE interpreted word boundary definition {item.Id} changed." );
	}
	pcreInterpretedBoundaryCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-interpreted-boundary-smoke", patterns = PcreInterpretedBoundaryCases.All.Count, cases = pcreInterpretedBoundaryCases, failed = 0 } ) );

var pcreInterpretedCutCases = 0;
foreach ( var item in PcreInterpretedCutCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE interpreted callee cut definition {item.Id} changed." );
	}
	pcreInterpretedCutCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-interpreted-cut-smoke", patterns = PcreInterpretedCutCases.All.Count, cases = pcreInterpretedCutCases, failed = 0 } ) );

var pcreInterpretedThenCases = 0;
foreach ( var item in PcreInterpretedThenCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE interpreted THEN assertion definition {item.Id} changed." );
	}
	pcreInterpretedThenCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-interpreted-then-smoke", patterns = PcreInterpretedThenCases.All.Count, cases = pcreInterpretedThenCases, failed = 0 } ) );

var pcreCompiledAnchorCases = 0;
foreach ( var item in PcreCompiledAnchorCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE compiled anchor policy definition {item.Id} changed." );
	}
	pcreCompiledAnchorCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-compiled-anchor-smoke", patterns = PcreCompiledAnchorCases.All.Count, cases = pcreCompiledAnchorCases, failed = 0 } ) );

var pcreReturnedSkipCases = 0;
foreach ( var item in PcreReturnedSkipCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE returned subroutine SKIP definition {item.Id} changed." );
	}
	pcreReturnedSkipCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-returned-skip-smoke", patterns = PcreReturnedSkipCases.All.Count, cases = pcreReturnedSkipCases, failed = 0 } ) );

var pcreUnmatchedSkipCases = 0;
foreach ( var item in PcreUnmatchedSkipCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE unmatched SKIP definition {item.Id} changed." );
	}
	pcreUnmatchedSkipCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-unmatched-skip-smoke", patterns = PcreUnmatchedSkipCases.All.Count, cases = pcreUnmatchedSkipCases, failed = 0 } ) );

var pcreAssertionSkipCases = 0;
foreach ( var item in PcreAssertionSkipCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE assertion SKIP definition {item.Id} changed." );
	}
	pcreAssertionSkipCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-assertion-skip-smoke", patterns = PcreAssertionSkipCases.All.Count, cases = pcreAssertionSkipCases, failed = 0 } ) );

var pcreStartAnchorSkipCases = 0;
foreach ( var item in PcreStartAnchorSkipCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE source start anchor SKIP definition {item.Id} changed." );
	}
	pcreStartAnchorSkipCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-start-anchor-skip-smoke", patterns = PcreStartAnchorSkipCases.All.Count, cases = pcreStartAnchorSkipCases, failed = 0 } ) );

var pcreCaptureAnchorSkipCases = 0;
foreach ( var item in PcreCaptureAnchorSkipCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE capture prefix anchor SKIP definition {item.Id} changed." );
	}
	pcreCaptureAnchorSkipCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-capture-anchor-skip-smoke", patterns = PcreCaptureAnchorSkipCases.All.Count, cases = pcreCaptureAnchorSkipCases, failed = 0 } ) );

var pcreAlternativeAnchorSkipCases = 0;
foreach ( var item in PcreAlternativeAnchorSkipCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE alternative source anchor SKIP definition {item.Id} changed." );
	}
	pcreAlternativeAnchorSkipCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-alternative-anchor-skip-smoke", patterns = PcreAlternativeAnchorSkipCases.All.Count, cases = pcreAlternativeAnchorSkipCases, failed = 0 } ) );

var pcreLookaheadAnchorSkipCases = 0;
foreach ( var item in PcreLookaheadAnchorSkipCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE positive lookahead source anchor SKIP definition {item.Id} changed." );
	}
	pcreLookaheadAnchorSkipCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-lookahead-anchor-skip-smoke", patterns = PcreLookaheadAnchorSkipCases.All.Count, cases = pcreLookaheadAnchorSkipCases, failed = 0 } ) );

var pcreAtomicAnchorSkipCases = 0;
foreach ( var item in PcreAtomicAnchorSkipCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE atomic group source anchor SKIP definition {item.Id} changed." );
	}
	pcreAtomicAnchorSkipCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-atomic-anchor-skip-smoke", patterns = PcreAtomicAnchorSkipCases.All.Count, cases = pcreAtomicAnchorSkipCases, failed = 0 } ) );

var pcreConditionalAnchorSkipCases = 0;
foreach ( var item in PcreConditionalAnchorSkipCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE conditional source anchor SKIP definition {item.Id} changed." );
	}
	pcreConditionalAnchorSkipCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-conditional-anchor-skip-smoke", patterns = PcreConditionalAnchorSkipCases.All.Count, cases = pcreConditionalAnchorSkipCases, failed = 0 } ) );

var pcreAssertionConditionAnchorSkipCases = 0;
foreach ( var item in PcreAssertionConditionAnchorSkipCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE assertion condition source anchor SKIP definition {item.Id} changed." );
	}
	pcreAssertionConditionAnchorSkipCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-assertion-condition-anchor-skip-smoke", patterns = PcreAssertionConditionAnchorSkipCases.All.Count, cases = pcreAssertionConditionAnchorSkipCases, failed = 0 } ) );

var pcreRepeatAnchorSkipCases = 0;
foreach ( var item in PcreRepeatAnchorSkipCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE mandatory repeat source anchor SKIP definition {item.Id} changed." );
	}
	pcreRepeatAnchorSkipCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-repeat-anchor-skip-smoke", patterns = PcreRepeatAnchorSkipCases.All.Count, cases = pcreRepeatAnchorSkipCases, failed = 0 } ) );

var pcreZeroRepeatAnchorSkipCases = 0;
foreach ( var item in PcreZeroRepeatAnchorSkipCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE exact-zero repeat source anchor SKIP definition {item.Id} changed." );
	}
	pcreZeroRepeatAnchorSkipCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-zero-repeat-anchor-skip-smoke", patterns = PcreZeroRepeatAnchorSkipCases.All.Count, cases = pcreZeroRepeatAnchorSkipCases, failed = 0 } ) );

var pcreStaticPrefixAnchorSkipCases = 0;
foreach ( var item in PcreStaticPrefixAnchorSkipCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE skipped static condition source anchor SKIP definition {item.Id} changed." );
	}
	pcreStaticPrefixAnchorSkipCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-static-prefix-anchor-skip-smoke", patterns = PcreStaticPrefixAnchorSkipCases.All.Count, cases = pcreStaticPrefixAnchorSkipCases, failed = 0 } ) );

var pcreVerbPrefixAnchorSkipCases = 0;
foreach ( var item in PcreVerbPrefixAnchorSkipCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE named verb prefix source anchor SKIP definition {item.Id} changed." );
	}
	pcreVerbPrefixAnchorSkipCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-verb-prefix-anchor-skip-smoke", patterns = PcreVerbPrefixAnchorSkipCases.All.Count, cases = pcreVerbPrefixAnchorSkipCases, failed = 0 } ) );

var pcreInterpretedSkipReplayCases = 0;
foreach ( var item in PcreInterpretedSkipReplayCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE interpreted named SKIP replay definition {item.Id} changed." );
	}
	pcreInterpretedSkipReplayCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-interpreted-skip-replay-smoke", patterns = PcreInterpretedSkipReplayCases.All.Count, cases = pcreInterpretedSkipReplayCases, failed = 0 } ) );

var pcreInterpretedForwardSkipCases = 0;
foreach ( var item in PcreInterpretedForwardSkipCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE interpreted forward SKIP definition {item.Id} changed." );
	}
	pcreInterpretedForwardSkipCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-interpreted-forward-skip-smoke", patterns = PcreInterpretedForwardSkipCases.All.Count, cases = pcreInterpretedForwardSkipCases, failed = 0 } ) );

var pcreInterpretedFirstLineCases = 0;
foreach ( var item in PcreInterpretedFirstLineCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE interpreted FIRSTLINE definition {item.Id} changed." );
	}
	pcreInterpretedFirstLineCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-interpreted-first-line-smoke", patterns = PcreInterpretedFirstLineCases.All.Count, cases = pcreInterpretedFirstLineCases, failed = 0 } ) );

var pcreInterpretedLookbehindEndCases = 0;
foreach ( var item in PcreInterpretedLookbehindEndCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE interpreted variable lookbehind definition {item.Id} changed." );
	}
	pcreInterpretedLookbehindEndCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-interpreted-lookbehind-end-smoke", patterns = PcreInterpretedLookbehindEndCases.All.Count, cases = pcreInterpretedLookbehindEndCases, failed = 0 } ) );

var pcreInterpretedAcceptPolicyCases = 0;
foreach ( var item in PcreInterpretedAcceptPolicyCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE interpreted ACCEPT policy definition {item.Id} changed." );
	}
	pcreInterpretedAcceptPolicyCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-interpreted-accept-policy-smoke", patterns = PcreInterpretedAcceptPolicyCases.All.Count, cases = pcreInterpretedAcceptPolicyCases, failed = 0 } ) );

var pcreAssertionAcceptStartCases = 0;
foreach ( var item in PcreAssertionAcceptStartCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE assertion ACCEPT match start definition {item.Id} changed." );
	}
	pcreAssertionAcceptStartCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-assertion-accept-start-smoke", patterns = PcreAssertionAcceptStartCases.All.Count, cases = pcreAssertionAcceptStartCases, failed = 0 } ) );

var pcreInterpretedAcceptedCallMarkCases = 0;
foreach ( var item in PcreInterpretedAcceptedCallMarkCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE interpreted accepted-call mark definition {item.Id} changed." );
	}
	pcreInterpretedAcceptedCallMarkCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-interpreted-accepted-call-mark-smoke", patterns = PcreInterpretedAcceptedCallMarkCases.All.Count, cases = pcreInterpretedAcceptedCallMarkCases, failed = 0 } ) );

var pcreConditionalAcceptMarkCases = 0;
foreach ( var item in PcreConditionalAcceptMarkCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE conditional ACCEPT mark definition {item.Id} changed." );
	}
	pcreConditionalAcceptMarkCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-conditional-accept-mark-smoke", patterns = PcreConditionalAcceptMarkCases.All.Count, cases = pcreConditionalAcceptMarkCases, failed = 0 } ) );

var pcreNonAtomicAcceptDispatchCases = 0;
foreach ( var item in PcreNonAtomicAcceptDispatchCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE non-atomic ACCEPT dispatch definition {item.Id} changed." );
	}
	pcreNonAtomicAcceptDispatchCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-nonatomic-accept-dispatch-smoke", patterns = PcreNonAtomicAcceptDispatchCases.All.Count, cases = pcreNonAtomicAcceptDispatchCases, failed = 0 } ) );

var pcreNoJitDirectiveCases = 0;
foreach ( var item in PcreNoJitDirectiveCases.All ) {
	if ( PcreMatchPolicyConsumer.Run( item ) != item.Outcomes ) {
		throw new InvalidOperationException( $"PCRE NO_JIT directive definition {item.Id} changed." );
	}
	pcreNoJitDirectiveCases += 64;
}
Console.WriteLine( JsonSerializer.Serialize( new { kind = "pcre-no-jit-directive-smoke", patterns = PcreNoJitDirectiveCases.All.Count, cases = pcreNoJitDirectiveCases, failed = 0 } ) );

Console.WriteLine( $"Icod.Expressions package smoke passed on {System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription}." );
