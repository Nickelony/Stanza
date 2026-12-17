using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Markup.Core;

namespace Nickelony.Stanza.Analyzers.Tests.Guards;

/// <summary>
/// Guards the shipped state the tool reads for each clean-up against the descriptors.
/// </summary>
[TestClass]
public sealed class DocCleanupTableGuardTests
{
	[TestMethod]
	public void EachCleanUpShipsAsItsDescriptorDoes()
	{
		var descriptors = RoslynTestHarness
			.AllAnalyzers.SelectMany(static analyzer => analyzer.SupportedDiagnostics)
			.GroupBy(static descriptor => descriptor.Id)
			.ToDictionary(static group => group.Key, static group => group.First());

		List<string> problems = [];

		foreach (DocCleanupEntry entry in DocCleanupTable.Entries)
		{
			if (!descriptors.TryGetValue(entry.Id, out DiagnosticDescriptor? descriptor))
			{
				problems.Add($"{entry.Id} has no descriptor");
			}
			else if (descriptor.IsEnabledByDefault != entry.ShipsOn)
			{
				problems.Add(
					$"{entry.Id} ships {(descriptor.IsEnabledByDefault ? "on" : "off")}, but the table says otherwise"
				);
			}
		}

		Assert.IsEmpty(problems, string.Join("; ", problems));
	}
}
