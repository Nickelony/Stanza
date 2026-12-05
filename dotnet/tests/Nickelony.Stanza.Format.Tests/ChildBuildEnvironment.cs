using System;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Nickelony.Stanza.Tests.Shared;

namespace Nickelony.Stanza.Format.Tests;

/// <summary>Keeps child builds from leaving a server or reading the SDK of the tests.</summary>
[TestClass]
public static class ChildBuildEnvironment
{
	// dotnet test points these at the SDK that runs the tests, and a temp directory has no global.json,
	// so a child dotnet on a newer SDK would load the targets of the older one. Without them it reads its own.
	private static readonly string[] s_sdkPaths = ["MSBuildSDKsPath", "MSBuildExtensionsPath"];

	// A node or a VBCSCompiler that outlives its test holds the temp output the test deletes.
	// The tool starts dotnet format and msbuild itself, so they inherit these from this process.
	[AssemblyInitialize]
	public static void PrepareChildBuilds(TestContext _)
	{
		foreach ((string name, string value) in ChildBuild.ServerSwitches)
			Environment.SetEnvironmentVariable(name, value);

		foreach (string name in s_sdkPaths)
			Environment.SetEnvironmentVariable(name, null);
	}
}
