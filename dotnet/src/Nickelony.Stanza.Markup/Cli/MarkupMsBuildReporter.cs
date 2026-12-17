using System.Collections.Generic;
using System.IO;
using Nickelony.Stanza.Markup.Configuration;
using Nickelony.Stanza.Markup.Core;
using Nickelony.Stanza.Markup.Core.Options;
using Nickelony.Stanza.Markup.Formatting;
using Nickelony.Stanza.Markup.Notices;
using Nickelony.Stanza.Shared;

namespace Nickelony.Stanza.Markup.Cli;

internal sealed class MarkupMsBuildReporter(TextWriter output, TextWriter error) : MarkupReporter(output, error)
{
	public override bool WritesSummary => false;

	public override void ReportFailure(string displayPath, string message, int? line, int? column, bool isError)
	{
		string level = GetLevelName(isError ? MarkupNoticeLevel.Error : MarkupNoticeLevel.Warning);

		// The layout raises a position below the first to the first,
		// so the fallback here covers only a failure that names none.
		// The shape always carries a position, or the Error List cannot navigate.
		int failureLine = line ?? MarkupFailure.FirstLine;
		int failureColumn = column ?? MarkupFailure.FirstColumn;

		Output.WriteLine(
			$"{MarkupLocation.Format(displayPath, failureLine, failureColumn)}: {level} {MarkupDiagnostics.ReportUnreadableFileId}: {ToolHost.ToReportLine(message)}"
		);
	}

	public override void ReportChanged(MarkupFileResult result, IReadOnlyDictionary<string, string> values, bool write)
	{
		foreach (MarkupEdit edit in result.Edits)
		{
			string level = ResolveLevel(values, edit.Id);

			Output.WriteLine(
				$"{MarkupLocation.Format(result.DisplayPath, edit.Line, edit.Column)}: {level} {edit.Id}: {ToolHost.ToReportLine(edit.Message)}"
			);
		}
	}

	/// <summary>MSBuild logs a suggestion or a silent fix as a message, with the severity as its label.</summary>
	private static string ResolveLevel(IReadOnlyDictionary<string, string> values, string id)
	{
		// The reprint is a formatter step, so no rule severity governs it.
		if (id == MarkupDiagnostics.ReprintDocumentationMemberBodyId)
			return "warning";

		string? severity = MarkupConfiguration.FindSeverity(values, id);

		if (MarkupOptionReader.Names(severity, "error"))
			return "error";

		if (MarkupOptionReader.Names(severity, "suggestion"))
			return "suggestion";

		return MarkupOptionReader.Names(severity, "silent") || MarkupOptionReader.Names(severity, "refactoring") ? "silent" : "warning";
	}

	/// <summary>MSBuild has no note level, so a note stays a plain line, which a build logs as a message.</summary>
	public override void ReportNotice(MarkupNotice notice)
	{
		string message = ToolHost.ToReportLine(notice.Message);

		if (notice.Level == MarkupNoticeLevel.Note)
		{
			string located = notice.DisplayPath is { } displayPath ? $"{MarkupLocation.Format(displayPath, notice.Line)}: " : string.Empty;
			Output.WriteLine($"note: {located}{message}");

			return;
		}

		// A notice about a file or a directory takes it as the origin, and its line when it has one, so the Error List can point at it.
		string origin = notice switch
		{
			{ DisplayPath: null } => "stanza-markup ",
			{ Line: null } => $"{notice.DisplayPath} ",
			_ => MarkupLocation.Format(notice.DisplayPath, notice.Line),
		};

		Output.WriteLine($"{origin}: {GetLevelName(notice.Level)} : {message}");
	}
}
