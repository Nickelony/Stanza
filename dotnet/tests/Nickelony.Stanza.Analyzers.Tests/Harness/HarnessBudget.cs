using System;
using System.Threading;

namespace Nickelony.Stanza.Analyzers.Tests.Harness;

/// <summary>Links harness calls to the runner's cancellation token.</summary>
internal static class HarnessBudget
{
	// A seed or batch can hang within a loop that has a longer limit.
	private static readonly TimeSpan s_limit = TimeSpan.FromMinutes(2);

	private static readonly AsyncLocal<CancellationTokenSource?> s_source = new();

	/// <summary>The token of the current test, which cancels a run that hangs.</summary>
	public static CancellationToken Token => s_source.Value?.Token ?? CancellationToken.None;

	/// <summary>Starts a test's budget, which its own token can also end.</summary>
	public static void Begin(CancellationToken cancellationToken) =>
		s_source.Value = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);

	/// <summary>Starts the budget of one seed or batch.</summary>
	/// <remarks>
	/// The runner bounds ordinary tests, including individual matrix rows.
	/// </remarks>
	public static void Restart() => s_source.Value?.CancelAfter(s_limit);

	public static void End()
	{
		s_source.Value?.Dispose();
		s_source.Value = null;
	}
}
