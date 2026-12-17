using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Nickelony.Stanza.Analyzers.Tests.Harness;

internal static class ConditionalSnippet
{
	public const string InferredArguments = """
		using System;
		using System.Linq.Expressions;
		#if EXTRA
		using Width = System.Int32;
		using Reader = Second;
		#else
		using Width = System.Int64;
		using Reader = First;
		#endif
		class First { public First(out long v) => v = 1; }
		class Second { public Second(out int v) => v = 1; }
		class C
		{
			void Make(Reader reader) { }
			void Construct()
			{
				Reader r = new(out var created);
				r = new(out var assigned);
				var cast = (Reader)new(out var converted);
				var named = new Reader(out var written);
				Make(new(out var argument));
				First known = new(out var stable);
				M(created, true);
				M(assigned, true);
				M(converted, true);
				M(written, true);
				M(argument, true);
				M(stable, true);
				N(created, x => x == null);
				N(assigned, x => x == null);
				N(converted, x => x == null);
				N(written, x => x == null);
				N(argument, x => x == null);
				N(stable, y => y == null);
			}

			void Read<T>(out T v) => v = default;
			void Read(long n, out long v) => v = n;
			void Read(int n, out int v) => v = n;
			int this[int n] => n;
			long this[long n] => n;
			int Get(int n) => n;
			long Get(long n) => n;
			void M(long n, bool enabled) { }
			void M(int n, bool cached) { }
			void N(long n, Func<object, bool> f) { }
			void N(int n, Expression<Func<object, bool>> f) { }
			void Run(Width w)
			{
				Read<
		#if EXTRA
					int
		#else
					long
		#endif
				>(out var typed);
				Read(
		#if EXTRA
					1,
		#else
					1L,
		#endif
					out var literal);
				Read(w, out var sibling);
				var result = Get(w);
				Read(1L, out var stable);
				M(typed, true);
				M(literal, true);
				M(sibling, true);
				M(result, true);
				M(Get(w), true);
				M(this[w], true);
				M(w + 1, true);
				N(Get(w), x => x == null);
				M(stable, true);
				N(typed, x => x == null);
				N(literal, x => x == null);
				N(sibling, x => x == null);
				N(result, x => x == null);
				N(stable, y => y == null);
			}
		}
		""";

	public static SemanticModel Compile(string source, bool extra, string? other = null)
	{
		var options = new CSharpParseOptions(preprocessorSymbols: extra ? ["EXTRA"] : []);
		SyntaxTree tree = CSharpSyntaxTree.ParseText(source, options);

		var compilation = CSharpCompilation.Create(
			assemblyName: "Fixture",

			syntaxTrees: other is null
				? [tree]
				: [tree, CSharpSyntaxTree.ParseText(other, options)],

			references: RoslynTestHarness.MetadataReferences,
			options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary)
		);

		Diagnostic[] errors =
		[
			.. compilation
				.GetDiagnostics()
				.Where(error => error.Severity == DiagnosticSeverity.Error),
		];

		Assert.IsEmpty(errors, string.Join("\n", errors.Select(error => error.ToString())));

		return compilation.GetSemanticModel(tree);
	}
}
