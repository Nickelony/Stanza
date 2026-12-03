using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;

namespace Nickelony.Stanza.Tests.Shared;

/// <summary>
/// Makes a directory that tells names apart by case, or skips the test where none can be made.
/// </summary>
internal static class CaseSensitiveDirectory
{
	// Windows marks an empty directory so with fsutil, which needs no elevation, and a Linux directory tells case apart already.
	public static string Create(TempDirectory directory, string name)
	{
		string path = Path.Combine(directory.Root, name);
		_ = Directory.CreateDirectory(path);

		if (OperatingSystem.IsWindows())
			RunFsutil(path);

		string probe = Path.Combine(path, "probe");
		File.WriteAllText(probe, string.Empty);

		bool sensitive = !File.Exists(Path.Combine(path, "PROBE"));
		File.Delete(probe);

		if (!sensitive)
		{
			ExpectedSkip.Skip(
				"No directory here tells names apart by case, as fsutil or the volume would have to."
			);
		}

		return path;
	}

	private static void RunFsutil(string path)
	{
		ProcessStartInfo start = new("fsutil.exe")
		{
			RedirectStandardOutput = true,
			RedirectStandardError = true,
			UseShellExecute = false,
			ArgumentList = { "file", "setCaseSensitiveInfo", path, "enable" },
		};

		try
		{
			using var process = Process.Start(start);

			if (process is null)
				return;

			// The output is short, so reading one stream to its end cannot block on the other.
			_ = process.StandardOutput.ReadToEnd();
			_ = process.StandardError.ReadToEnd();

			process.WaitForExit();
		}
		catch (Exception exception) when (exception is Win32Exception or InvalidOperationException)
		{
			// A machine without fsutil leaves the directory as it is, and the probe skips the test.
		}
	}
}
