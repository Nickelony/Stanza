using Nickelony.Stanza.Markup.Core.DocComments;

namespace Nickelony.Stanza.Tests.Shared;

internal static class DocLayoutFixtures
{
	internal static DocLayoutOptions ReprintLayout(
		int contentWidth,
		int indentSize = DocLayoutOptions.DefaultIndentSize,
		bool indentWithTabs = false
	)
	{
		return new DocLayoutOptions(
			ContentWidth: contentWidth,
			TabColumns: 4,
			MinTailWords: DocLayoutOptions.DefaultMinTailWords,
			MinLineWords: DocLayoutOptions.DefaultMinLineWords,
			MaxOverflowColumns: DocLayoutOptions.DefaultMaxOverflowColumns,
			IndentSize: indentSize,
			IndentText: true,
			BlockElements: DocBlockElements.Minimal,
			IndentWithTabs: indentWithTabs
		);
	}
}
