#Requires -Version 5.1
<#
.SYNOPSIS
	Writes the analyzer package sample for the formatter and compiler floor checks.

.PARAMETER Directory
	The consumer project directory.

.EXAMPLE
	./.github/scripts/Write-AnalyzerSample.ps1 -Directory Consumer
#>
[CmdletBinding()]
param(
	[Parameter(Mandatory = $true)]
	[string] $Directory
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

# ZA0017 belongs to Stanza. The package defaults to Recommended at suggestion.
Set-Content -LiteralPath (Join-Path $Directory '.editorconfig') -Value @(
	'root = true'
	''
	'[*.cs]'
	'dotnet_diagnostic.ZA0017.severity = warning'
)

# The missing blank line before Value triggers ZA0017. The namespace and static methods keep CA1050 and CA1822 quiet.
Set-Content -LiteralPath (Join-Path $Directory 'Smoke.cs') -Value @(
	'namespace Consumer;'
	''
	'public sealed class Smoke'
	'{'
	'    public static int M() => 1;'
	'    public static int N() => 2;'
	'    public int Value { get; set; }'
	'}'
)
