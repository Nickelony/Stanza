#Requires -Version 5.1
<#
.SYNOPSIS
	Formats repository files with stanza-format and stanza-markup, built from this repository.

.DESCRIPTION
	Without a switch, formats the files git reports as changed, as docs/csharp/Format-command-reference.md says,
	then every markup file of the repository, whichever product it belongs to.
	Both tools are built from their projects first, and that build builds the Stanza analyzers in Debug,
	the output `dotnet format` loads, so a run never applies a stale rule.
	docs/csharp/Format-command-reference.md lists the steps and the checks.

.PARAMETER All
	Formats the whole solution.

.PARAMETER Check
	Checks the whole solution and the markup files without writing, and fails when a step would change a file.
	Both checks run whatever the first reports. An unexpected exit code from either tool ends the check with code 2.

.EXAMPLE
	./dotnet/format.ps1
#>
[CmdletBinding()]
param(
	[switch]$All,
	[switch]$Check
)

# The error preference stays Continue: each exit code is checked below,
# and under Stop, Windows PowerShell would end the run at a line the tool writes to a redirected error stream.
Set-StrictMode -Version Latest

$format = Join-Path $PSScriptRoot 'src/Nickelony.Stanza.Format/Nickelony.Stanza.Format.csproj'
$markup = Join-Path $PSScriptRoot 'src/Nickelony.Stanza.Markup/Nickelony.Stanza.Markup.csproj'

# A crash on Windows can have a negative exit code, so normalize failures before taking the maximum.
function Get-ToolExitCode {
	param([int] $Code)

	if ($Code -in 0, 1) {
		return $Code
	}

	return 2
}

# Returns the exit code of the run, which the script exits with once it is back in the caller's directory.
function Invoke-Format {
	# The build runs no analyzer, so a layout the run is about to fix in the tools' own sources cannot stop them from building.
	foreach ($project in @($format, $markup)) {
		& dotnet build $project -c Debug --nologo --verbosity quiet -p:RunAnalyzers=false -p:TreatWarningsAsErrors=false | Out-Host

		if ($LASTEXITCODE -ne 0) {
			Write-Host "Failed to build $(Split-Path $project -Leaf) and the Stanza analyzers." -ForegroundColor Red
			return $LASTEXITCODE
		}
	}

	$arguments = @()

	if ($All) {
		$arguments += '--all'
	}

	if ($Check) {
		$arguments += '--check'
	}

	& dotnet run --project $format -c Debug --no-build -- @arguments $PSScriptRoot | Out-Host
	$formatExitCode = Get-ToolExitCode $LASTEXITCODE

	# A write run that failed leaves the markup files for the next run, but a check reports what each tool finds.
	if ($formatExitCode -ne 0 -and -not $Check) {
		return $formatExitCode
	}

	# The tool manifest pins released tools only, so stanza-format finds no stanza-markup there, and the one built here runs instead.
	# The run starts at the root of the repository, above this script's directory, so the markup files of every product take part.
	# The root has no global.json, so the run may take a newer SDK than the pin, which a run without a build does not need.
	$command = if ($Check) { @('check', '.', '--strict') } else { @('format', '.') }

	Push-Location ..

	try {
		& dotnet run --project $markup -c Debug --no-build -- @command | Out-Host
		$markupExitCode = Get-ToolExitCode $LASTEXITCODE
	}
	finally {
		Pop-Location
	}

	return [Math]::Max($formatExitCode, $markupExitCode)
}

# The dotnet commands run from this script's directory, where global.json pins the SDK, wherever the script is called from.
Push-Location $PSScriptRoot

try {
	$exitCode = Invoke-Format
}
finally {
	Pop-Location
}

exit $exitCode
