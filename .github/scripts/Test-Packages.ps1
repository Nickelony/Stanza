#Requires -Version 5.1

<#
.SYNOPSIS
	Checks the packed files and builds consumers from the same directory.

.PARAMETER Directory
	The directory that holds the packages from a Release build.

.EXAMPLE
	../.github/scripts/Test-Packages.ps1 -Directory artifacts
#>
[CmdletBinding()]
param(
	[string] $Directory = 'artifacts'
)

$ErrorActionPreference = 'Stop'

Set-StrictMode -Version Latest

$feed = (Resolve-Path -LiteralPath $Directory).ProviderPath
& (Join-Path $PSScriptRoot 'Assert-PackageSet.ps1') -Directory $feed

$project = 'tests/Nickelony.Stanza.Packages.Tests'

Push-Location -LiteralPath (Join-Path $PSScriptRoot '../../dotnet')

try {
	# Each run proves both categories passed without picking up the results of a previous run.
	$results = Join-Path "$project/TestResults" ([guid]::NewGuid().ToString('N'))

	dotnet test $project -c Release --no-build --environment "STANZA_PACKAGE_DIRECTORY=$feed" --logger trx --results-directory $results

	if ($LASTEXITCODE -ne 0) {
		throw "Checking the packages in $feed failed (exit code $LASTEXITCODE)."
	}

	& (Join-Path $PSScriptRoot 'Assert-ExpectedSkips.ps1') -Results $results -Packages
}
finally {
	Pop-Location
}
