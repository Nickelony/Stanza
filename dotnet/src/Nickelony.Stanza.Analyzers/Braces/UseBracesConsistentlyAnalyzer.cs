using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Diagnostics;
using Microsoft.CodeAnalysis.Text;

namespace Nickelony.Stanza.Analyzers.Braces;

[DiagnosticAnalyzer(LanguageNames.CSharp)]
internal sealed class UseBracesConsistentlyAnalyzer() : StanzaRuleAnalyzer(StanzaRules.UseBracesConsistently)
{
	protected override void Analyze(SyntaxNodeAnalysisContext context)
	{
		var options = StanzaOptions.From(context.Options, context.Node.SyntaxTree);

		if (options.PreferBraces is false)
			return;

		SourceText sourceText = context.Node.SyntaxTree.GetText(context.CancellationToken);
		ImmutableArray<BraceTarget> bodies = BraceEdits.FindBodiesToWrap(sourceText, BraceTargets.GetTargets(context.Node));

		if (bodies.IsEmpty)
		{
			CountFollowedBodies(context);
			return;
		}

		if (BraceEdits.IsWaitingForCollapse(context, rule: Rule, options, sourceText))
			return;

		CountFollowedBodies(context);

		foreach (BraceTarget target in bodies)
		{
			context.CancellationToken.ThrowIfCancellationRequested();

			context.ReportDiagnostic(
				Diagnostic.Create(
					descriptor: Descriptor,
					location: target.Body.GetFirstToken().GetLocation(),
					additionalLocations: [target.Body.GetLocation()],
					properties: new FixOptions(TabColumns: options.TabColumns, IndentStepColumns: options.IndentStepColumns).ToProperties()
				)
			);
		}
	}

	/// <summary>
	/// Counts for a survey each braced body of a statement whose bodies the rule judges, which is one that spans
	/// several lines.
	/// </summary>
	private void CountFollowedBodies(SyntaxNodeAnalysisContext context)
	{
		if (context.Options is not SurveyOptions survey)
			return;

		ImmutableArray<BraceTarget> targets = BraceTargets.GetTargets(context.Node);

		if (!BraceTargets.HasMultiLineTarget(targets))
			return;

		foreach (BraceTarget target in targets)
		{
			if (target.Block is not null)
				survey.AddFollowed(Descriptor.Id);
		}
	}
}
