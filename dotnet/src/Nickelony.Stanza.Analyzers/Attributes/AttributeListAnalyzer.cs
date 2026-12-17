using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Nickelony.Stanza.Analyzers.Attributes;

/// <summary>Base of the two attribute list rules, which share the lists they judge and the way they report.</summary>
internal abstract class AttributeListAnalyzer(StanzaRule rule) : StanzaRuleAnalyzer(rule)
{
	protected sealed override void Analyze(SyntaxNodeAnalysisContext context)
	{
		ImmutableArray<AttributeEdit> edits = CreateEdits((AttributeListSyntax)context.Node, context);

		// Most lists need no edit, so the options are read only for a list that has one.
		if (edits.IsEmpty)
			return;

		var options = StanzaOptions.From(context.Options, context.Node.SyntaxTree);

		foreach (AttributeEdit edit in edits)
		{
			if (!StanzaRuleState.IsTheOwningHalf(scope: context, options, rule: Rule, position: edit.Anchor.Start))
				continue;

			// The change rides the diagnostic, so the fix applies it without finding every edit of the file again.
			context.ReportDiagnostic(
				Diagnostic.Create(
					Descriptor,
					location: Location.Create(context.Node.SyntaxTree, edit.Anchor),
					properties: new FixOptions(Change: edit.Change).ToProperties()
				)
			);
		}
	}

	protected abstract ImmutableArray<AttributeEdit> CreateEdits(AttributeListSyntax list, SyntaxNodeAnalysisContext context);
}
