namespace Nickelony.Stanza.Analyzers;

/// <summary>The rule that owns a run of statements, by what the run holds.</summary>
internal enum RunFamily
{
	Declaration,
	Invocation,
	Assertion,
	Await,
	Yield,
	Subscription,
	Assignment,
	LocalFunction,
}
