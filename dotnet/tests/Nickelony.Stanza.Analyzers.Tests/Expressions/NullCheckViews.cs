using System.Linq;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Nickelony.Stanza.Analyzers.Tests.Expressions;

internal static class NullCheckViews
{
	public const string Headers = """
		using System.Linq;
		class C
		{
			void Run(string[] names)
			{
				try { Console.WriteLine(names[0]); }
				catch (Exception) when (names.Any(x => x == null)) { Console.WriteLine("missing"); }
				if (names.Any(x => x == null)) throw new ArgumentException();
				while (names.Any(x => x == null)) names[0] = "";
				do { Console.WriteLine(names.Length); } while (names.Any(x => x == null));
				for (int i = 0; names.Any(x => x == null); i++) Console.WriteLine(i);
				foreach (var name in names.Where(x => x != null)) Console.WriteLine(name);
				using (names.Where(x => x != null).GetEnumerator()) { Console.WriteLine(names); }
				lock (names.Where(x => x != null)) { Console.WriteLine(names); }
			}
		}
		""";

	public const string Operators = """
		partial class Token
		{
			public static bool operator ==(Token left, Token right) => true;
			public static bool operator !=(Token left, Token right) => false;
			public override bool Equals(object other) => true;
			public override int GetHashCode() => 0;
		}


		""";

	public static string ReadConditionalDeclaration(string shape, string check)
	{
		const string start = "partial class Token { }\n#if EXTRA\n";
		string end = "#endif\nclass C { bool M(Token x) => " + check + "; }\n";

		return shape switch
		{
			"parameter" => Operators
				+ "class C { bool M(\n#if EXTRA\nint a, Token x\n#else\nint b, object x\n#endif\n) => "
				+ check
				+ "; }",

			"field" => Operators
				+ "class C {\n#if EXTRA\nint a; Token x;\n#else\nint b; object x;\n#endif\nbool M() => "
				+ check
				+ "; }",

			"alias" =>
				"#if EXTRA\nusing A = System.Int32;\nusing Input = Token;\n#else\nusing B = System.Int32;\nusing Input = System.Object;\n#endif\n"
					+ Operators
					+ "class C { bool M(Input x) => "
					+ check
					+ "; }",

			"modifier" => start
				+ Operators.Replace("partial class", "partial\n#if DEBUG\n#endif\nclass")
				+ end,

			"name" => start
				+ Operators.Replace("class Token", "class\n#if OLD\nTokenX\n#else\nToken\n#endif\n")
				+ end,

			"interface" => """
				partial interface IToken<T> where T : class, IToken<T> { }
				#if EXTRA
				partial interface IToken<T> where T : class, IToken<T>
				{
					static abstract bool operator ==(T left, T right);
					static abstract bool operator !=(T left, T right);
				}
				#endif
				class C { bool M<T>(T x) where T : class, IToken<T> =>
				"""
				+ check
				+ "; }",

			_ => throw new System.ArgumentException(shape),
		};
	}

	public static void AssertSameOperators(string source, AnalyzerRunResult result)
	{
		foreach (bool extra in new[] { false, true })
		{
			Assert.AreSequenceEqual(
				ReadOperators(source, extra),
				ReadOperators(result.FixedText, extra)
			);
		}
	}

	private static string[] ReadOperators(string source, bool extra)
	{
		SemanticModel model = ConditionalSnippet.Compile(source, extra);

		return
		[
			.. model
				.SyntaxTree.GetRoot()
				.DescendantNodes()
				.OfType<BinaryExpressionSyntax>()
				.Select(binary => model.GetSymbolInfo(binary).Symbol)
				.OfType<IMethodSymbol>()
				.Where(method => method.MethodKind == MethodKind.UserDefinedOperator)
				.Select(method => method.ToDisplayString()),
		];
	}

	public const string Computed =
		"""
			using System.Threading.Tasks;
			#if EXTRA
			using W = System.Int32;
			using StorageAlias = Second;
			using Result = Token;
			#else
			using W = System.Int64;
			using StorageAlias = First;
			using Result = System.Object;
			#endif

			"""
		+ Operators
		+ """
			class First { public First Me() => this; public object Read() => new object(); }
			class Second { public Second Me() => this; public Token Read() => new Token(); }
			class C
			{
				object Get(long n) => new object();
				Token Get(int n) => new Token();
				Task<Result> Load() => Task.FromResult(new Result());
				async Task<bool> Run(W w, StorageAlias s, First stable, Task<object> task)
				{
					var value = await Load();
					var chained = s?.Me()?.Read();
					return Get(w) == null || s?.Read() == null || chained == null ||
						(s.Read() ?? null) == null || (w > 0 ? s.Read() : null) == null ||
						await Load() == null || value == null ||
						stable?.Me()?.Read() == null || await task == null;
				}
			}
			""";
}
