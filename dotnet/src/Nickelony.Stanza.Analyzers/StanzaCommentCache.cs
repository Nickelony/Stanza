using System.Collections.Generic;
using System.Collections.Immutable;
using System.Threading;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Text;

namespace Nickelony.Stanza.Analyzers;

/// <summary>Caches a tree's comments, documentation comments and directive markers, from one trivia walk.</summary>
internal static class StanzaCommentCache
{
	public static bool HasDocumentationComment(SyntaxTree syntaxTree, CancellationToken cancellationToken) =>
		ReadTriviaMarkers(syntaxTree, cancellationToken).HasDocumentationComment;

	/// <summary>Scans the file's text on each call, so a rule can skip a file before the trivia walk.</summary>
	/// <remarks>
	/// A marker may be a false alarm, as a <c>//</c> in a string is, but never a miss.
	/// </remarks>
	private static TriviaMarkers ReadTriviaMarkers(SyntaxTree syntaxTree, CancellationToken cancellationToken)
	{
		SourceText sourceText = syntaxTree.GetText(cancellationToken);

		bool documentationComment = false;
		bool comment = false;

		for (int position = 0; position + 1 < sourceText.Length; position++)
		{
			cancellationToken.ThrowIfCancellationRequested();

			if (sourceText[position] != '/')
				continue;

			char opener = sourceText[position + 1];

			if (opener is not ('/' or '*'))
				continue;

			comment = true;

			// The third character of `///` and `/**` repeats the opener,
			// which marks a possible documentation comment; `////` and `/**/` match too.
			if (position + 2 < sourceText.Length && sourceText[position + 2] == opener)
				documentationComment = true;

			if (documentationComment)
				break;
		}

		return new TriviaMarkers(documentationComment, comment);
	}

	public static ImmutableArray<SyntaxTrivia> GetComments(SyntaxTree syntaxTree, CancellationToken cancellationToken) =>
		GetTriviaSnapshot(syntaxTree, cancellationToken).Comments;

	public static ImmutableArray<SyntaxTrivia> GetDocumentationComments(SyntaxTree syntaxTree, CancellationToken cancellationToken) =>
		GetTriviaSnapshot(syntaxTree, cancellationToken).DocumentationComments;

	/// <summary>Includes unverified markers so a label cannot cross one to name another region.</summary>
	public static ImmutableArray<SyntaxTrivia> GetAllRegionMarkers(SyntaxTree syntaxTree, CancellationToken cancellationToken) =>
		GetTriviaSnapshot(syntaxTree, cancellationToken).RegionMarkers;

	public static ImmutableArray<SyntaxTrivia> GetRegionMarkers(SyntaxTree syntaxTree, CancellationToken cancellationToken)
	{
		TriviaSnapshot snapshot = GetTriviaSnapshot(syntaxTree, cancellationToken);

		if (snapshot.RegionMarkers.IsEmpty || snapshot.ConditionalDirectiveMarkers.IsEmpty)
			return snapshot.RegionMarkers;

		return s_regions.GetOrCompute(syntaxTree, state: cancellationToken, static (tree, token) => ReadVerifiedRegions(tree, token));
	}

	/// <summary>The <c>#pragma warning</c> directives of a tree.</summary>
	public static ImmutableArray<SyntaxTrivia> GetPragmaMarkers(SyntaxTree syntaxTree, CancellationToken cancellationToken) =>
		GetTriviaSnapshot(syntaxTree, cancellationToken).PragmaMarkers;

	/// <summary>The <c>#if</c> and <c>#endif</c> directives of a tree, in active and inactive code.</summary>
	public static ImmutableArray<SyntaxTrivia> GetConditionalBlockMarkers(SyntaxTree syntaxTree, CancellationToken cancellationToken) =>
		GetTriviaSnapshot(syntaxTree, cancellationToken).ConditionalBlockMarkers;

	/// <summary>Every conditional directive of a tree, in active and inactive code.</summary>
	public static ImmutableArray<SyntaxTrivia> GetConditionalDirectiveMarkers(SyntaxTree syntaxTree, CancellationToken cancellationToken) =>
		GetTriviaSnapshot(syntaxTree, cancellationToken).ConditionalDirectiveMarkers;

	private static TriviaSnapshot GetTriviaSnapshot(SyntaxTree syntaxTree, CancellationToken cancellationToken) =>
		s_triviaCache.GetOrCompute(syntaxTree, state: cancellationToken, static (tree, token) => ReadTriviaSnapshot(tree, token));

	private static TriviaSnapshot ReadTriviaSnapshot(SyntaxTree syntaxTree, CancellationToken cancellationToken)
	{
		SyntaxNode root = syntaxTree.GetRoot(cancellationToken);

		// Whether a file has a comment is read from its text without a walk, and Roslyn keeps a flag for directives,
		// so a file that carries neither is answered with no walk at all.
		if (!root.ContainsDirectives && !ReadTriviaMarkers(syntaxTree, cancellationToken).HasComment)
		{
			return new TriviaSnapshot(
				Comments: [],
				DocumentationComments: [],
				RegionMarkers: [],
				ConditionalBlockMarkers: [],
				ConditionalDirectiveMarkers: [],
				PragmaMarkers: []
			);
		}

		ImmutableArray<SyntaxTrivia>.Builder comments = ImmutableArray.CreateBuilder<SyntaxTrivia>();
		ImmutableArray<SyntaxTrivia>.Builder documentationComments = ImmutableArray.CreateBuilder<SyntaxTrivia>();
		ImmutableArray<SyntaxTrivia>.Builder regionMarkers = ImmutableArray.CreateBuilder<SyntaxTrivia>();
		ImmutableArray<SyntaxTrivia>.Builder conditionalBlockMarkers = ImmutableArray.CreateBuilder<SyntaxTrivia>();
		ImmutableArray<SyntaxTrivia>.Builder conditionalDirectiveMarkers = ImmutableArray.CreateBuilder<SyntaxTrivia>();
		ImmutableArray<SyntaxTrivia>.Builder pragmaMarkers = ImmutableArray.CreateBuilder<SyntaxTrivia>();

		foreach (SyntaxTrivia trivia in root.DescendantTrivia())
		{
			cancellationToken.ThrowIfCancellationRequested();

			if (StanzaTrivia.IsComment(trivia))
			{
				comments.Add(trivia);

				if (StanzaTrivia.IsDocumentationComment(trivia))
					documentationComments.Add(trivia);

				continue;
			}

			if (trivia.GetStructure() is not DirectiveTriviaSyntax directive)
				continue;

			if (directive is RegionDirectiveTriviaSyntax or EndRegionDirectiveTriviaSyntax)
				regionMarkers.Add(trivia);

			if (directive is IfDirectiveTriviaSyntax or EndIfDirectiveTriviaSyntax)
				conditionalBlockMarkers.Add(trivia);

			if (StanzaSyntax.IsConditionalDirective(trivia))
				conditionalDirectiveMarkers.Add(trivia);

			if (directive is PragmaWarningDirectiveTriviaSyntax)
				pragmaMarkers.Add(trivia);

			if (!CarriesAMessage(directive))
				CollectDirectiveComments(directive, comments);
		}

		return new TriviaSnapshot(
			Comments: comments.ToImmutable(),
			DocumentationComments: documentationComments.ToImmutable(),
			RegionMarkers: regionMarkers.ToImmutable(),
			ConditionalBlockMarkers: conditionalBlockMarkers.ToImmutable(),
			ConditionalDirectiveMarkers: conditionalDirectiveMarkers.ToImmutable(),
			PragmaMarkers: pragmaMarkers.ToImmutable()
		);
	}

	/// <summary>
	/// Checks every branch together, since a string can hide even the directive that activates a marker.
	/// </summary>
	private static ImmutableArray<SyntaxTrivia> ReadVerifiedRegions(SyntaxTree syntaxTree, CancellationToken cancellationToken)
	{
		TriviaSnapshot snapshot = GetTriviaSnapshot(syntaxTree, cancellationToken);
		ImmutableArray<SyntaxTrivia> boundaries = snapshot.ConditionalDirectiveMarkers;
		HashSet<int> visible = ReadVisibleMarkers(syntaxTree, boundaries, cancellationToken);
		ImmutableArray<SyntaxTrivia>.Builder verified = ImmutableArray.CreateBuilder<SyntaxTrivia>();

		int index = 0;
		int depth = 0;

		bool uncertain = false;

		foreach (SyntaxTrivia candidate in snapshot.RegionMarkers)
		{
			cancellationToken.ThrowIfCancellationRequested();

			while (index < boundaries.Length && boundaries[index].SpanStart < candidate.SpanStart)
			{
				SyntaxTrivia boundary = boundaries[index++];

				if (boundary.IsKind(SyntaxKind.IfDirectiveTrivia))
					depth++;
				else if (boundary.IsKind(SyntaxKind.EndIfDirectiveTrivia) && depth > 0)
					depth--;

				// A missing boundary can change which branch the parser reads. Resume only after a visible outer end.
				if (!visible.Contains(boundary.SpanStart))
					uncertain = true;
				else if (depth == 0 && boundary.IsKind(SyntaxKind.EndIfDirectiveTrivia))
					uncertain = false;
			}

			if (!uncertain && visible.Contains(candidate.SpanStart))
				verified.Add(candidate);
		}

		return verified.ToImmutable();
	}

	private static HashSet<int> ReadVisibleMarkers(
		SyntaxTree syntaxTree,
		ImmutableArray<SyntaxTrivia> boundaries,
		CancellationToken cancellationToken
	)
	{
		// Comment out the conditional directives without shifting positions or removing any string delimiters.
		// Inside a string or block comment the replacement stays data, so no comment starts at that position.
		List<TextChange> changes = new(boundaries.Length);

		foreach (SyntaxTrivia boundary in boundaries)
			changes.Add(new TextChange(new TextSpan(boundary.SpanStart, 2), "//"));

		SourceText text = syntaxTree.GetText(cancellationToken).WithChanges(changes);
		SyntaxTree tree = CSharpSyntaxTree.ParseText(text, (CSharpParseOptions)syntaxTree.Options, cancellationToken: cancellationToken);
		HashSet<int> visible = [];

		foreach (SyntaxTrivia trivia in tree.GetRoot(cancellationToken).DescendantTrivia())
		{
			cancellationToken.ThrowIfCancellationRequested();

			if (
				trivia.IsKind(SyntaxKind.SingleLineCommentTrivia)
				|| trivia.GetStructure() is RegionDirectiveTriviaSyntax { IsActive: true } or EndRegionDirectiveTriviaSyntax { IsActive: true }
			)
			{
				visible.Add(trivia.SpanStart);
			}
		}

		return visible;
	}

	/// <summary>Collects the comments on a directive line, which the trivia walk of the tree does not enter.</summary>
	private static void CollectDirectiveComments(DirectiveTriviaSyntax directive, ImmutableArray<SyntaxTrivia>.Builder comments)
	{
		foreach (SyntaxTrivia trivia in directive.DescendantTrivia())
		{
			if (StanzaTrivia.IsComment(trivia))
				comments.Add(trivia);
		}
	}

	/// <summary>Whether the directive's text is a message, such as a region name, that no comment rule edits.</summary>
	private static bool CarriesAMessage(DirectiveTriviaSyntax directive) =>
		directive is RegionDirectiveTriviaSyntax or EndRegionDirectiveTriviaSyntax or ErrorDirectiveTriviaSyntax or WarningDirectiveTriviaSyntax;

	/// <summary>One trivia walk per tree serves every comment rule, instead of one walk for each.</summary>
	private static readonly WeakCache<SyntaxTree, TriviaSnapshot> s_triviaCache = new();

	/// <summary>
	/// The region rules share one extra parse only on trees that have regions and conditional directives.
	/// </summary>
	private static readonly WeakCache<SyntaxTree, ImmutableArray<SyntaxTrivia>> s_regions = new();

	private readonly record struct TriviaMarkers(bool HasDocumentationComment, bool HasComment);

	private sealed record TriviaSnapshot(
		ImmutableArray<SyntaxTrivia> Comments,
		ImmutableArray<SyntaxTrivia> DocumentationComments,
		ImmutableArray<SyntaxTrivia> RegionMarkers,
		ImmutableArray<SyntaxTrivia> ConditionalBlockMarkers,
		ImmutableArray<SyntaxTrivia> ConditionalDirectiveMarkers,
		ImmutableArray<SyntaxTrivia> PragmaMarkers
	);
}
