#Requires -Version 5.1
<#
.SYNOPSIS
	Runs the gates of CI and of the release gate on this machine, in CI's order, and stops at the first failure.

.DESCRIPTION
	Runs these parts in this order, each in its own directory of the repository:

	dotnet     Builds the solution of dotnet/ in Release, runs its tests and fails a skip that no test states as a design.
	soak       Runs the tests of the Soak category with the seed count of -Soak, and runs only when -Soak sets one.
	format     Runs dotnet/format.ps1 -Check, which checks the solution with stanza-format and the markup with `stanza-markup check . --strict`.
	release    Runs the changelog steps of the release scripts on their fixtures.
	pack       Packs the solution into dotnet/artifacts and checks that it holds exactly the packages that ship.
	roslyn     Runs the analyzer tests on the newer Roslyn that dotnet/Directory.Packages.props names.
	audit      Restores the solution with the NuGet audit codes as errors.
	prose      Runs Vale over the repository.
	js         Runs the npm gates of js/eslint-plugin/.
	stylelint  Runs the npm gates of js/stylelint-config/, after building js/eslint-plugin/.
	site       Runs the npm gates of site/, after building js/eslint-plugin/ and installing js/stylelint-config/.
	python     Runs pytest, Ruff, mypy and the tool's own check of its source and tests in py/.

	The release gate also runs the package smoke tests, the Roslyn and .NET 8 floors, and the tests on Windows, Linux and macOS,
	which need its runners.

.PARAMETER Only
	The parts to run, such as `-Only dotnet,js`; by default every part but the soak runs.

.PARAMETER Soak
	The number of seeds each soak test runs. With a count, the soak part runs after the dotnet part.

.PARAMETER Python
	The interpreter the python part runs, with the dev extra of py/pyproject.toml installed; defaults to py/.venv, then to python on PATH.

.EXAMPLE
	./verify.ps1

.EXAMPLE
	./verify.ps1 -Only dotnet -Soak 200
#>
[CmdletBinding()]
param(
	[string[]] $Only,

	[ValidateRange(1, 1000000)]
	[int] $Soak,

	[string] $Python
)

# The error preference stays Continue: each exit code is checked below,
# and under Stop, Windows PowerShell would end the run at a line a tool writes to a redirected error stream.
$ErrorActionPreference = 'Continue'

Set-StrictMode -Version Latest

$parts = @('dotnet', 'soak', 'format', 'release', 'pack', 'roslyn', 'audit', 'prose', 'js', 'stylelint', 'site', 'python')

# `powershell -File` passes `dotnet,js` as one string, so each value is split on its commas.
$selected = @(
	$Only |
		ForEach-Object { $_ -split ',' } |
		ForEach-Object { $_.Trim().ToLowerInvariant() } |
		Where-Object { $_.Length -gt 0 }
)

$unknown = @($selected | Where-Object { $parts -notcontains $_ })

if ($unknown.Count -gt 0) {
	Write-Host "verify.ps1 has no part named $($unknown -join ', '). The parts are $($parts -join ', ')." -ForegroundColor Red
	exit 1
}

if ($selected -contains 'soak' -and $Soak -eq 0) {
	Write-Host 'The soak part needs a seed count, such as -Soak 200.' -ForegroundColor Red
	exit 1
}

if ($selected.Count -eq 0) {
	$selected = @($parts | Where-Object { $_ -ne 'soak' })
}

if ($Soak -gt 0 -and $selected -notcontains 'soak') {
	$selected += 'soak'
}

# Vitest fails every test file under a lowercase drive letter, so the root takes the capital one.
$root = $PSScriptRoot

if ($root -match '^[a-z]:') {
	$root = $root.Substring(0, 1).ToUpperInvariant() + $root.Substring(1)
}

# The results stay in TestResults/ of this checkout, which .gitignore leaves out, so two checkouts can run at once.
$results = Join-Path $root 'TestResults/verify'
$scripts = Join-Path $root '.github/scripts'
$script:built = @{}

# A step that runs a repository script with -Throws fails by its exception alone,
# because the exit code is then whatever the script's last git or dotnet call left.
function Invoke-Step {
	param(
		[string] $Name,
		[string] $Directory,
		[scriptblock] $Command,
		[switch] $Throws
	)

	Write-Host "==> $Name" -ForegroundColor Cyan
	Push-Location -LiteralPath (Join-Path $root $Directory) -ErrorAction Stop

	try {
		$global:LASTEXITCODE = 0
		& $Command
		$code = $LASTEXITCODE
	}
	catch {
		Write-Host "$Name failed: $($_.Exception.Message)" -ForegroundColor Red
		exit 1
	}
	finally {
		Pop-Location
	}

	if ($code -ne 0 -and -not $Throws) {
		Write-Host "$Name failed with exit code $code." -ForegroundColor Red
		exit $code
	}
}

function Assert-Command {
	param(
		[string] $Name,
		[string] $Hint
	)

	if (-not (Get-Command $Name -ErrorAction SilentlyContinue)) {
		Write-Host "$Name is not on PATH. $Hint" -ForegroundColor Red
		exit 1
	}
}

# A part that needs the output of another builds it once, whichever part asks first.
function Invoke-Once {
	param(
		[string] $Key,
		[scriptblock] $Command
	)

	if (-not $script:built.ContainsKey($Key)) {
		& $Command
		$script:built[$Key] = $true
	}
}

function Invoke-SolutionBuild {
	Invoke-Once 'solution' {
		Invoke-Step 'Build the solution in Release' 'dotnet' { dotnet build Nickelony.Stanza.slnx -c Release }
	}
}

function Invoke-NpmInstall {
	param([string] $Directory)

	Assert-Command 'npm' 'Install the Node.js that site/.node-version names.'
	Invoke-Once "npm $Directory" { Invoke-Step "Install the packages of $Directory" $Directory { npm ci } }
}

function Invoke-JsBuild {
	Invoke-NpmInstall 'js/eslint-plugin'
	Invoke-Once 'js' { Invoke-Step 'Build js/eslint-plugin' 'js/eslint-plugin' { npm run build } }
}

# Runs a test command into a fresh results directory, then fails a skip the run did not state as a design.
function Invoke-Tests {
	param(
		[string] $Name,
		[string] $Label,
		[string[]] $Arguments,
		[switch] $SoakRun
	)

	$output = Join-Path $results $Label

	if (Test-Path -LiteralPath $output) {
		Remove-Item -LiteralPath $output -Recurse -Force
	}

	$all = @('test') + $Arguments + @('--logger', 'trx', '--results-directory', $output)

	Invoke-Step $Name 'dotnet' { dotnet @all }
	Invoke-Step 'Check the skipped tests' '.' { & (Join-Path $scripts 'Assert-ExpectedSkips.ps1') -Results $output -Soak:$SoakRun } -Throws
}

foreach ($part in $parts) {
	if ($selected -notcontains $part) {
		continue
	}

	switch ($part) {
		'dotnet' {
			Invoke-SolutionBuild
			Invoke-Tests 'Test the solution' 'tests' @('Nickelony.Stanza.slnx', '-c', 'Release', '--no-build')
		}

		'soak' {
			Invoke-SolutionBuild

			# Each soak test reads the count from the environment, so the variable lives only as long as the run.
			$previous = $env:STANZA_SOAK_SEEDS
			$env:STANZA_SOAK_SEEDS = "$Soak"

			try {
				$arguments = @('Nickelony.Stanza.slnx', '-c', 'Release', '--no-build', '--filter', 'TestCategory=Soak')
				Invoke-Tests "Run the soak with $Soak seeds" 'soak' $arguments -SoakRun
			}
			finally {
				$env:STANZA_SOAK_SEEDS = $previous
			}
		}

		'format' {
			Invoke-Step 'Check formatting, analyzer rules and markup' 'dotnet' { & (Join-Path $root 'dotnet/format.ps1') -Check }
		}

		'release' {
			Invoke-Step 'Test the changelog steps of the release scripts' '.' { & (Join-Path $scripts 'Test-ReleaseScripts.ps1') } -Throws
		}

		'pack' {
			Invoke-SolutionBuild

			# A leftover package would fail the check of the package set, so the directory starts empty.
			Invoke-Step 'Pack the solution' 'dotnet' {
				if (Test-Path -LiteralPath artifacts) {
					Remove-Item -LiteralPath artifacts -Recurse -Force
				}

				dotnet pack Nickelony.Stanza.slnx -c Release --no-build -o artifacts
			}

			Invoke-Step 'Check the package set' 'dotnet' { & (Join-Path $scripts 'Assert-PackageSet.ps1') -Directory artifacts } -Throws
		}

		'roslyn' {
			$project = 'tests/Nickelony.Stanza.Analyzers.Tests/Nickelony.Stanza.Analyzers.Tests.csproj'
			Invoke-Tests 'Test the analyzers on the newer Roslyn' 'roslyn' @($project, '-c', 'Release', '-p:StanzaNewestRoslyn=true')
		}

		# The forced restore also takes the test project back from the newer Roslyn of the part above.
		'audit' {
			Invoke-Step 'Audit the packages' 'dotnet' { dotnet restore Nickelony.Stanza.slnx --force -p:StanzaAuditStrict=true }
		}

		'prose' {
			Assert-Command 'vale' 'Install Vale from https://vale.sh/docs/install.'
			Invoke-Step 'Check the prose' '.' { vale '--glob=!**/{bin,obj,artifacts}/**' . }
		}

		'js' {
			Invoke-JsBuild

			foreach ($run in @('typecheck', 'test', 'format:check', 'lint')) {
				Invoke-Step "npm run $run in js/eslint-plugin" 'js/eslint-plugin' { npm run $run }
			}
		}

		'stylelint' {
			# The lint loads the plugin from js/eslint-plugin/dist.
			Invoke-JsBuild
			Invoke-NpmInstall 'js/stylelint-config'

			foreach ($run in @('test', 'format:check', 'lint')) {
				Invoke-Step "npm run $run in js/stylelint-config" 'js/stylelint-config' { npm run $run }
			}
		}

		'site' {
			# The lint loads JS Stanza from its build and extends the stylelint config, which reads its own packages.
			Invoke-JsBuild
			Invoke-NpmInstall 'js/stylelint-config'
			Invoke-NpmInstall 'site'

			foreach ($run in @('format:check', 'lint', 'typecheck', 'test', 'build')) {
				Invoke-Step "npm run $run in site" 'site' { npm run $run }
			}
		}

		'python' {
			# A relative path names a file from the current directory, which the steps leave for py/, so a path with a separator is resolved here.
			if ($Python -match '[\\/]') {
				$Python = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Python)
			}
			elseif (-not $Python) {
				$interpreter = if ($env:OS -eq 'Windows_NT') { 'Scripts/python.exe' } else { 'bin/python' }
				$venv = Join-Path $root "py/.venv/$interpreter"
				$Python = if (Test-Path -LiteralPath $venv) { $venv } else { 'python' }
			}

			Assert-Command $Python 'Create py/.venv and run `python -m pip install -e ".[dev]"` in py/, or name an interpreter with -Python.'

			# The source of this checkout comes first, so an editable install of another checkout cannot stand in for it.
			$previous = $env:PYTHONPATH
			$env:PYTHONPATH = (@((Join-Path $root 'py/src'), $previous) -ne $null -ne '') -join [System.IO.Path]::PathSeparator

			try {
				$checks = [ordered]@{
					'pytest' = @('-m', 'pytest')
					'ruff check' = @('-m', 'ruff', 'check', '.')
					'ruff format --check' = @('-m', 'ruff', 'format', '--check', '.')
					'mypy' = @('-m', 'mypy')
					'the check of the source' = @('-m', 'nickelony_stanza', 'check', 'src')
					'the check of the tests' = @('-m', 'nickelony_stanza', 'check', '--disable', 'ZA3055', 'tests')
				}

				foreach ($check in $checks.Keys) {
					$arguments = $checks[$check]
					Invoke-Step "Run $check in py" 'py' { & $Python @arguments }
				}
			}
			finally {
				$env:PYTHONPATH = $previous
			}
		}
	}
}

Write-Host "Every part passed: $($selected -join ', ')." -ForegroundColor Green
