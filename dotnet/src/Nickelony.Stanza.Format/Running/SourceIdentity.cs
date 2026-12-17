using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Nickelony.Stanza.Format.Planning;

namespace Nickelony.Stanza.Format.Running;

/// <summary>Windows identifies a file by its volume and 128-bit file ID, together the native FILE_ID_INFO.</summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly record struct SourceIdentity(ulong Volume, Guid FileId)
{
	/// <summary>Checks only paths the run could merge, before any command writes a file.</summary>
	public static void CheckCaseCollisions(FormatFacts facts, bool whole, Func<string, SourceIdentity?> readIdentity)
	{
		IEnumerable<string> paths = facts.CompiledFiles.Select(static file => file.Path);

		if (!whole)
		{
			// A selected path may itself differ in case from the name MSBuild reports.
			ImmutableArray<string> selected = facts.SolutionSources.IsDefault ? facts.InScopeFiles : facts.SolutionSources;

			HashSet<string> scope = new(selected, StringComparer.OrdinalIgnoreCase);
			HashSet<string> compiled = new(paths, StringComparer.OrdinalIgnoreCase);

			paths = paths.Where(scope.Contains).Concat(selected.Where(compiled.Contains));
		}

		foreach (
			IGrouping<string, string> names in paths.Distinct(StringComparer.Ordinal).GroupBy(static path => path, StringComparer.OrdinalIgnoreCase)
		)
		{
			if (names.Count() == 1)
				continue;

			string? first = null;
			SourceIdentity? identity = null;

			foreach (string name in names)
			{
				if (readIdentity(name) is not { } current)
					continue;

				if (identity is { } other && (current.Volume != other.Volume || current.FileId != other.FileId))
				{
					throw new FormatRunException(
						$"the source paths '{first}' and '{name}' differ only in case but name distinct files. Rename one before formatting on Windows."
					);
				}

				first = name;
				identity = current;
			}
		}
	}

	public static SourceIdentity? Find(string path)
	{
		// FILE_FLAG_BACKUP_SEMANTICS allows a directory handle. No access to the file's contents is needed.
		const int backupSemantics = 0x02000000;
		const int fileIdInfo = 18;

		using SafeFileHandle handle = OpenEntry(
			path,
			access: 0,
			share: FileShare.ReadWrite | FileShare.Delete,
			attributes: IntPtr.Zero,
			mode: FileMode.Open,
			flags: backupSemantics,
			template: IntPtr.Zero
		);

		if (
			!handle.IsInvalid
			&& TryReadFileId(handle, informationClass: fileIdInfo, out SourceIdentity identity, size: Marshal.SizeOf<SourceIdentity>())
		)
		{
			return identity;
		}

		int error = Marshal.GetLastWin32Error();

		// MSBuild can list a generated file before it or its directory exists.
		if (handle.IsInvalid && error is 2 or 3)
			return null;

		throw new FormatRunException($"could not compare the path '{path}': {new Win32Exception(error).Message}");
	}

	[DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern SafeFileHandle OpenEntry(
		string path,
		int access,
		FileShare share,
		IntPtr attributes,
		FileMode mode,
		int flags,
		IntPtr template
	);

	[DllImport("kernel32.dll", EntryPoint = "GetFileInformationByHandleEx", SetLastError = true)]
	private static extern bool TryReadFileId(SafeFileHandle handle, int informationClass, out SourceIdentity identity, int size);
}
