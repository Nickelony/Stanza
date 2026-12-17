using System.Collections.Generic;
using System.Threading;

namespace Nickelony.Stanza.Markup.Configuration;

// Timeout is shared by every section of the same header in the same real file.

/// <summary>One section of an <c>.editorconfig</c>, read once for each spelling of the file that holds it.</summary>
internal sealed record EditorConfigSection(string Directory, string Glob, IReadOnlyDictionary<string, string> Values, SectionTimeout Timeout);

/// <summary>Whether a header ran out of time in one file, after which its sections there reach no file.</summary>
internal sealed class SectionTimeout
{
	private int _timedOut;

	public bool HasTimedOut => Volatile.Read(ref _timedOut) != 0;

	/// <summary>Records that the header ran out of time, and returns whether this call was the first to.</summary>
	public bool MarkTimedOut() => Interlocked.Exchange(ref _timedOut, 1) == 0;
}
