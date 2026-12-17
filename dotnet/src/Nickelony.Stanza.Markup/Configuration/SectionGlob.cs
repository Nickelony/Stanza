using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;

namespace Nickelony.Stanza.Markup.Configuration;

/// <summary>Matches a path against an <c>.editorconfig</c> section header as Roslyn does.</summary>
/// <remarks>
/// The translation follows Roslyn's and writes its regex, so a section reaches the files it reaches in the build.
/// </remarks>
internal static class SectionGlob
{
	/// <summary>The translation recurses into each brace, so a header that nests them deeper is refused.</summary>
	internal const int MaxNesting = 64;

	/// <summary>The translation of each header, made once, not once for each path matched.</summary>
	private static readonly ConcurrentDictionary<string, Compiled> s_cache = new(StringComparer.Ordinal);

	/// <summary>How long the backtracking engine may spend on one path before the section reaches no file.</summary>
	private static readonly TimeSpan s_matchTimeout = TimeSpan.FromSeconds(1);

	/// <summary>
	/// Whether the header matches the path of a file relative to the directory of its <c>.editorconfig</c>.
	/// </summary>
	public static bool IsMatch(string glob, string relativePath) => IsMatch(glob, relativePath, out _);

	/// <summary>Matches as the other overload, and says whether the match ran out of time.</summary>
	public static bool IsMatch(string glob, string relativePath, out bool timedOut)
	{
		Compiled compiled = s_cache.GetOrAdd(glob, Compile);
		timedOut = false;

		if (compiled.Matcher is not { } matcher)
			return false;

		// Roslyn matches the path below the directory with a slash before it, and writes a backslash as a slash only where it separates.
		string candidate = "/" + (Path.DirectorySeparatorChar == '/' ? relativePath : relativePath.Replace(Path.DirectorySeparatorChar, '/'));

		Match match;

		try
		{
			if (compiled.Ranges.Count == 0)
				return matcher.IsMatch(candidate);

			match = matcher.Match(candidate);
		}
		catch (RegexMatchTimeoutException)
		{
			// Only a header too large for the linear engine can time out, and it then reaches no file.
			timedOut = true;
			return false;
		}

		// Each range captures the number it met, and the number must lie between its bounds.
		if (!match.Success)
			return false;

		for (int index = 0; index < compiled.Ranges.Count; index++)
		{
			(int min, int max) = compiled.Ranges[index];

			if (
				!int.TryParse(
					s: match.Groups[index + 1].Value,
					style: NumberStyles.AllowLeadingSign,
					provider: CultureInfo.InvariantCulture,
					result: out int number
				)
				|| number < min
				|| number > max
			)
			{
				return false;
			}
		}

		return true;
	}

	/// <summary>Whether Roslyn reads the header as a glob; a header it refuses matches no file there.</summary>
	public static bool TryValidate(string glob, [NotNullWhen(false)] out string? refusal)
	{
		Compiled compiled = s_cache.GetOrAdd(glob, Compile);
		refusal = compiled.Refusal;

		return compiled.Matcher is not null;
	}

	private static Compiled Compile(string glob)
	{
		StringBuilder builder = new("^");

		// A header without a slash matches a file name at any depth; one with a slash but not before it is read from the directory.
		if (!glob.Contains('/'))
			builder.Append(".*/");
		else if (glob[0] != '/')
			builder.Append('/');

		Translation translation = new(glob, builder);

		if (!translation.TryCompilePathList(parsingChoice: false))
			return Compiled.From(translation.Refusal ?? "Roslyn does not read it as a glob");

		builder.Append('$');

		try
		{
			return new(BuildRegex(builder.ToString()), translation.Ranges, Refusal: null);
		}
		catch (ArgumentException exception)
		{
			// A class can escape a character into a regex construct, such as `[\p]`, that the regex parser rejects.
			return Compiled.From(exception.Message);
		}
	}

	/// <summary>Builds the matcher on the linear engine, which finds Roslyn's match and cannot stall.</summary>
	/// <remarks>
	/// A header past the linear engine's limit of about 200 literals takes Roslyn's engine with a time limit.
	/// </remarks>
	private static Regex BuildRegex(string pattern)
	{
		try
		{
			return new Regex(pattern, RegexOptions.NonBacktracking);
		}
		catch (NotSupportedException)
		{
			return new Regex(pattern, RegexOptions.None, s_matchTimeout);
		}
	}

	private sealed record Compiled(Regex? Matcher, List<(int Min, int Max)> Ranges, string? Refusal)
	{
		public static Compiled From(string refusal) => new(Matcher: null, Ranges: [], refusal);
	}

	/// <summary>Roslyn's lexer and parser of a section name, which writes the regex as it reads.</summary>
	private sealed class Translation(string glob, StringBuilder builder)
	{
		private int _position;

		/// <summary>How many braces enclose the alternative being read.</summary>
		private int _depth;

		public List<(int Min, int Max)> Ranges { get; } = [];

		/// <summary>Why the header is refused, the first reason the parse met.</summary>
		public string? Refusal { get; private set; }

		private bool IsDone => _position >= glob.Length;

		private bool Refuse(string refusal)
		{
			Refusal ??= refusal;
			return false;
		}

		/// <summary>
		/// Reads a list of path items, up to a comma or a closing brace when it reads an alternative.
		/// </summary>
		public bool TryCompilePathList(bool parsingChoice)
		{
			while (!IsDone)
			{
				char current = glob[_position];

				switch (current)
				{
					case '*' when _position + 1 < glob.Length && glob[_position + 1] == '*':
						// A double star matches any text, separators included.
						_position += 2;
						builder.Append(".*");
						break;

					case '*':
						_position++;
						builder.Append("[^/]*");
						break;

					case '?':
						// Roslyn reads a question mark as any character, a separator included.
						_position++;
						builder.Append('.');
						break;

					// A range whose bound does not parse refuses the header, rather than falling back to alternatives.
					case '{':
						if (!TryCompileRange() && (Refusal is not null || !TryCompileChoice()))
							return false;

						break;

					case '}'
					or ',':
						// The end of an alternative, which outside braces Roslyn refuses.
						_position++;
						return parsingChoice || Refuse($"a '{current}' stands outside any braces");

					case '[':
						_position++;
						builder.Append('[');

						if (!TryCompileCharacterClass())
							return false;

						break;

					case '\\':
						// A backslash writes the character after it as itself.
						_position++;

						if (IsDone)
							return Refuse("a backslash at the end of the header escapes nothing");

						builder.Append(Regex.Escape(glob[_position++].ToString()));
						break;

					default:
						_position++;
						builder.Append(Regex.Escape(current.ToString()));
						break;
				}
			}

			// An alternative the header ends inside was never closed.
			return !parsingChoice || Refuse("a '{' is not closed");
		}

		/// <summary>Reads <c>{num1..num2}</c> as a number the match checks against the bounds.</summary>
		/// <remarks>
		/// A brace that holds no range is left for <see cref="TryCompileChoice"/>.
		/// </remarks>
		private bool TryCompileRange()
		{
			int saved = _position;
			_position++;

			if (ReadNumber() is { } start && TryEat('.') && TryEat('.') && ReadNumber() is { } end && TryEat('}'))
			{
				// Roslyn reads any Unicode digit as part of the number, and then parses only an Int32 written in ASCII digits.
				if (!TryParseBound(start, out int first) || !TryParseBound(end, out int last))
					return Refuse($"the range '{{{start}..{end}}}' has a bound that is not a 32-bit whole number");

				Ranges.Add(first < last ? (first, last) : (last, first));
				builder.Append("(-?[0-9]+)");

				return true;
			}

			_position = saved;
			return false;
		}

		private static bool TryParseBound(string text, out int value) =>
			int.TryParse(s: text, style: NumberStyles.AllowLeadingSign, provider: CultureInfo.InvariantCulture, result: out value);

		private string? ReadNumber()
		{
			int start = _position;

			if (!IsDone && glob[_position] == '-')
				_position++;

			while (!IsDone && char.IsDigit(glob[_position]))
				_position++;

			string number = glob[start.._position];

			return number.Length == 0 || number == "-" ? null : number;
		}

		private bool TryEat(char expected)
		{
			if (IsDone || glob[_position] != expected)
				return false;

			_position++;
			return true;
		}

		/// <summary>
		/// Reads <c>{a,b}</c> as alternatives, each a path list of its own; <c>{a}</c> and <c>{}</c> are
		/// alternations too.
		/// </summary>
		private bool TryCompileChoice()
		{
			// Past the brace, which TryCompileRange left in place.
			_position++;
			builder.Append("(?:");

			if (++_depth > MaxNesting)
				return Refuse($"it nests braces more than {MaxNesting} deep");

			while (TryCompilePathList(parsingChoice: true))
			{
				// A path list inside braces ends after a comma or a closing brace.
				if (glob[_position - 1] == ',')
				{
					builder.Append('|');
					continue;
				}

				builder.Append(')');
				_depth--;

				return true;
			}

			return false;
		}

		/// <summary>Reads a class up to its closing bracket, which a leading <c>!</c> negates.</summary>
		/// <remarks>
		/// As in Roslyn, an escape is copied into the class as written, and <c>[!a]</c> matches <c>/</c>.
		/// </remarks>
		private bool TryCompileCharacterClass()
		{
			if (!IsDone && glob[_position] == '!')
			{
				builder.Append('^');
				_position++;
			}

			while (!IsDone)
			{
				char current = glob[_position++];

				switch (current)
				{
					case '-':
						builder.Append(current);
						break;

					case '\\':
						if (IsDone)
							return Refuse("a backslash at the end of the header escapes nothing");

						builder.Append('\\').Append(glob[_position++]);
						break;

					case ']':
						builder.Append(current);
						return true;

					default:
						builder.Append(Regex.Escape(current.ToString()));
						break;
				}
			}

			return Refuse("the character class is not closed");
		}
	}
}
