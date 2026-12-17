using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Packages.Tests;

internal static class PackageFeed
{
	internal static string DirectoryPath()
	{
		string path =
			Environment.GetEnvironmentVariable("STANZA_PACKAGE_DIRECTORY")
			?? RepositoryPaths.Below("dotnet", "artifacts");

		Assert.IsTrue(
			Directory.Exists(path) && Directory.GetFiles(path, "*.nupkg").Length > 0,
			$"No packages in {path}. Run verify.ps1 -Only pack to build and check them."
		);

		return path;
	}
}
