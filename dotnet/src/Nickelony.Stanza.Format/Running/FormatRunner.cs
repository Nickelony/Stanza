using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Threading;
using Nickelony.Stanza.Format.Planning;
using Nickelony.Stanza.Shared;

namespace Nickelony.Stanza.Format.Running;

/// <summary>Runs the steps of a plan in order, and writes each command and what it printed.</summary>
internal sealed class FormatRunner(
	string root,
	TextWriter output,
	TextWriter error,
	CancellationToken cancellationToken,
	ImmutableDictionary<string, string>? projectEnvironment = null,
	FormatFacts? facts = null
)
{
	/// <summary>
	/// A command line is cut at this length where it is shown, as a batch of paths can run to thousands of characters.
	/// </summary>
	private const int ShownCommandLength = 400;

	/// <summary>The most times a step runs while it changes a file, as a fix can open work for another rule.</summary>
	private const int MaxPasses = 3;

	private readonly ProcessEcho _echo = new(output, error);
	private byte[]? _fingerprintBuffer;

	/// <summary>
	/// A check reports each step that would change a file, and a write run stops at the first step that fails,
	/// so no later pass builds on a half-made one; a step that could not run ends a check too.
	/// </summary>
	public ImmutableArray<FormatStep> Run(ImmutableArray<FormatStep> steps, bool check)
	{
		List<FormatStep> failed = [];

		foreach (FormatStep step in steps)
		{
			output.WriteLine();
			output.WriteLine($"==> {step.Title}");

			if (TryRunStep(step))
				continue;

			failed.Add(step);

			if (!check)
				break;
		}

		return [.. failed];
	}

	private bool TryRunStep(FormatStep step)
	{
		if (step.Kind is FormatStepKind.Commands or FormatStepKind.Diagnostics or FormatStepKind.Markup)
			return TryRunCommands(step);

		if (step.Kind == FormatStepKind.ReportOnly)
			return RunReport(step);

		ImmutableArray<string> problems = step.Kind switch
		{
			FormatStepKind.SourceLayout => CollectSourceLayoutDrift(step),
			FormatStepKind.LineEndings => CollectWrongLineEndings(step),
			_ => FormatChecks.CollectMarkedFiles(GitRepository.ReadMarkedFiles(root, step.Scope, cancellationToken), step.Scope),
		};

		foreach (string problem in problems)
			output.WriteLine($"    {ToolHost.EscapeNonPrintingCharacters(problem)}");

		return problems.IsEmpty;
	}

	/// <summary>Prints what the commands report and passes what they find, as no step applies these fixes.</summary>
	/// <remarks>
	/// A command that exits with neither 0 nor a change code of the step could not run, and ends the run.
	/// </remarks>
	private bool RunReport(FormatStep step)
	{
		bool found = false;

		foreach (ImmutableArray<string> command in step.Commands)
		{
			output.WriteLine($"    {ToolHost.EscapeNonPrintingCharacters(BuildShownCommand(command))}");

			ProcessResult result = RunStepCommand(step, command, echo: _echo);
			found |= result.ExitCode != 0;
		}

		if (found)
			output.WriteLine("    No step applies the fixes of these rules, and their findings do not fail the check.");

		return true;
	}

	private ImmutableArray<string> CollectWrongLineEndings(FormatStep step)
	{
		string listing = GitRepository.ReadLineEndings(root, step.Scope, cancellationToken);
		return FormatChecks.CollectWrongLineEndings(listing, step.Scope);
	}

	private bool TryRunCommands(FormatStep step)
	{
		for (int pass = 1; ; pass++)
		{
			string before = step.Watched.IsEmpty ? string.Empty : ReadFingerprint(step.Watched);

			bool changed = false;
			int? remaining = step.Kind == FormatStepKind.Markup && facts?.MarkupScan is { ReportEmpty: true } scan ? scan.Paths.Length : null;

			// A check goes on past a command that would change a file, so each command reports; a write run has no change code.
			foreach (ImmutableArray<string> command in step.Commands)
			{
				output.WriteLine($"    {ToolHost.EscapeNonPrintingCharacters(BuildShownCommand(command))}");

				ProcessResult result = RunStepCommand(step, command, echo: _echo);

				// An explicit name the markup tool disables or cannot claim earns one note instead of a directory warning.
				if (remaining is not null)
					remaining -= result.Error.Split('\n').Count(static line => line.StartsWith("note: ", StringComparison.Ordinal));

				if (result.ExitCode != 0)
				{
					output.WriteLine($"    The command exited with code {result.ExitCode}.");
					changed = true;
				}
			}

			if (changed)
				return false;

			if (remaining == 0)
			{
				error.WriteLine($"{ToolHost.ErrorPrefix}.: holds no file this run inspects.");
				return false;
			}

			if (step.Watched.IsEmpty || ReadFingerprint(step.Watched) == before)
				return true;

			if (pass == MaxPasses)
			{
				output.WriteLine($"    Pass {pass} still changed a file, so a second run of stanza-format may change more.");
				return true;
			}

			output.WriteLine($"    Pass {pass} changed a file, so the step runs again.");
		}
	}

	/// <summary>
	/// A source passes when it matches CSharpier but for its line endings and each gap of one blank line or none.
	/// </summary>
	private ImmutableArray<string> CollectSourceLayoutDrift(FormatStep step)
	{
		// Each batch of files is a command, and the files checked add up.
		List<string> drift = [];
		List<string> unformatted = [];

		int checkedFiles = 0;
		int exitCode = 0;

		bool summarized = true;

		foreach (ImmutableArray<string> command in step.Commands)
		{
			ProcessResult check = RunStepCommand(step, command, echo: null);
			CSharpierReport report = FormatChecks.ReadCSharpierReport(check.Output + "\n" + check.Error);

			// CSharpier exits with the change code for a failure too, so a failure line ends the run.
			ImmutableArray<string> failures = report.Failures;

			if (check.ExitCode != 0 && !failures.IsEmpty)
			{
				string more = failures.Length > 1 ? $" (and {failures.Length - 1} more line(s))" : string.Empty;
				throw new FormatRunException($"{step.Title} could not run, as CSharpier reported: {failures[0]}{more}");
			}

			drift.AddRange(report.Unknown);
			unformatted.AddRange(report.Unformatted);

			checkedFiles += Math.Max(report.CheckedFiles, 0);
			exitCode = Math.Max(exitCode, check.ExitCode);
			summarized &= report.CheckedFiles >= 0;
		}

		string workingDirectory = Path.GetFullPath(step.WorkingDirectory, root);

		// A project file is compared exactly, as no rule pass writes one.
		// The sources share one server, as a host for each costs most of a second,
		// and a formatted repository can have hundreds that differ only in blank lines.
		using CSharpierServer? server = unformatted.Any(FormatPlanner.IsSource)
			? CSharpierServer.Start(command: step.Server, workingDirectory, requestTimeout: step.ServerTimeout, cancellationToken)
			: null;

		ImmutableArray<bool> drifts = ProcessRunner.RunEach(
			[.. unformatted],
			path => !FormatPlanner.IsSource(path) || DriftsFromCSharpier(server!, Path.GetFullPath(path, workingDirectory)),
			cancellationToken
		);

		for (int index = 0; index < drifts.Length; index++)
		{
			if (drifts[index])
				drift.Add(SlashPath.ToRelative(root, Path.GetFullPath(unformatted[index], workingDirectory)));
		}

		// A check of no file is not a check, but CSharpier ignores a file a scoped check names, and says so in its summary.
		if (!summarized || (checkedFiles == 0 && step.Scope.IsDefault))
			drift.Add($"CSharpier checked no file (exit code {exitCode}).");

		return [.. drift];
	}

	/// <summary>Whether the source differs from CSharpier's layout in more than blank lines and line endings.</summary>
	private static bool DriftsFromCSharpier(CSharpierServer server, string fullPath)
	{
		string actual = File.ReadAllText(fullPath);
		return !FormatChecks.MatchesApartFromBlankLines(server.Format(fullPath, actual), actual);
	}

	/// <summary>
	/// Ends the run when the command exits with neither 0 nor one of the step's change codes, as it then failed.
	/// </summary>
	private ProcessResult RunStepCommand(FormatStep step, ImmutableArray<string> command, ProcessEcho? echo)
	{
		string workingDirectory = Path.GetFullPath(step.WorkingDirectory, root);

		ImmutableDictionary<string, string> environment = step.Environment;

		if (
			projectEnvironment is not null
			&& command is ["format", string target, ..]
			&& Path.GetExtension(target).ToUpperInvariant() is ".CSPROJ" or ".VBPROJ"
		)
		{
			environment = environment.SetItems(projectEnvironment);
		}

		// A list sent for profile selection gets a note for every disabled or unclaimed file.
		bool skipNotes = command[0] == "stanza-markup" && facts is { MarkupScan.IsDirectory: false } or { InScopeFiles.IsEmpty: false };
		bool layoutScan = command[0] == "csharpier" && command[2] != ".";
		bool msbuild = step.Kind == FormatStepKind.ReportOnly;

		if (skipNotes)
			echo = msbuild ? new ProcessEcho(TextWriter.Null, error) : new ProcessEcho(output, TextWriter.Null);

		if (layoutScan && echo is not null)
			echo = new ProcessEcho(TextWriter.Null, error);

		ProcessResult result = ProcessRunner.Run(
			fileName: "dotnet",
			arguments: command,
			workingDirectory,
			echo,
			cancellationToken,
			environment: environment
		);

		if (skipNotes)
			WriteScanReport(msbuild ? output : error, msbuild ? result.Output : result.Error);

		if (layoutScan)
		{
			result = result with { Output = FormatChecks.ReadLayoutOutput(result.Output, command) };

			if (echo is not null)
				output.Write(ToolHost.EscapeNonPrintingCharacters(result.Output, keepLineLayout: true));
		}

		if (result.ExitCode != 0 && !step.ChangeExitCodes.Contains(result.ExitCode))
			throw new FormatRunException($"{step.Title} could not run, as the command exited with code {result.ExitCode}.");

		return result;
	}

	/// <summary>A directory scan prints no note for a file no profile claims or its settings disable.</summary>
	internal static void WriteScanReport(TextWriter writer, string report)
	{
		using StringReader reader = new(report);

		while (reader.ReadLine() is { } line)
		{
			// An MSBuild finding can start with a file named "note: ...". A closing parenthesis alone can end a file name.
			if (line.StartsWith("note: ", StringComparison.Ordinal) && !IsMarkupFinding(line))
				continue;

			writer.WriteLine(ToolHost.EscapeNonPrintingCharacters(line));
		}
	}

	private static bool IsMarkupFinding(string line)
	{
		return line.Contains("): error ", StringComparison.Ordinal)
			|| line.Contains("): warning ", StringComparison.Ordinal)
			|| line.Contains("): suggestion ", StringComparison.Ordinal)
			|| line.Contains("): silent ", StringComparison.Ordinal);
	}

	private string ReadFingerprint(ImmutableArray<string> paths)
	{
		using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

		byte[] buffer = _fingerprintBuffer ??= new byte[64 * 1024];
		Span<byte> length = stackalloc byte[sizeof(long)];

		foreach (string path in paths)
		{
			string fullPath = Path.Combine(root, path);

			using FileStream? stream = File.Exists(fullPath) ? File.OpenRead(fullPath) : null;

			// A separator can occur in the data. A length marks each boundary and leaves -1 for a missing file.
			BinaryPrimitives.WriteInt64LittleEndian(length, stream?.Length ?? -1);
			hash.AppendData(length);

			if (stream is null)
				continue;

			int count;

			while ((count = stream.Read(buffer)) > 0)
				hash.AppendData(buffer.AsSpan(0, count));
		}

		return Convert.ToHexString(hash.GetHashAndReset());
	}

	private static string BuildShownCommand(ImmutableArray<string> command)
	{
		string shown = "dotnet " + string.Join(' ', command.Select(static argument => argument.Contains(' ') ? $"\"{argument}\"" : argument));
		return shown.Length <= ShownCommandLength ? shown : $"{shown[..ShownCommandLength]}... ({command.Length} arguments)";
	}
}
