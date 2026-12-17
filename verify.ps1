#Requires -Version 5.1

<#
.SYNOPSIS
	Runs the shared CI and release checks locally and stops at the first failure.

.DESCRIPTION
	A successful run must leave the checkout as it found it. GitHub Actions also requires a clean start.
	Runs these parts in this order, each in its own directory of the repository:

	dotnet     Builds the solution in Release and runs its tests outside Matrix.
	matrix     Runs the Matrix category of the analyzer tests.
	rule-states Runs every RuleStates combination without the seeded tests.
	soak       Runs the exhaustive rule matrices and the seeded tests when -Soak gives a seed count.

	format     Runs dotnet/format.ps1 -Check, which checks the solution with stanza-format and the markup with `stanza-markup check . --strict`.

	release    Tests the changelog steps and the verification script on fixtures.
	survey     Runs the tests of dotnet/survey.ps1 on fixture solutions and a fixture repository, which pack and build the analyzers and stanza-format.
	pack       Packs the solution into dotnet/artifacts, checks the files and builds consumers from those packages.

	roslyn     Runs the analyzer tests outside Matrix on the newest stable Roslyn listed on nuget.org.
	audit      Restores the solution with the NuGet audit codes as errors.

	prose      Runs Vale over the repository.

	js         Runs the npm gates of js/eslint-plugin/.
	js-build   Only installs and builds the plugin, for the pack smoke.
	js-compat  Builds, checks types and tests against an installed ESLint, without changing it. Run this part alone.
	stylelint  Runs the npm gates of js/stylelint-config/, after building js/eslint-plugin/.
	site       Runs the npm gates of site/, after building js/eslint-plugin/ and installing js/stylelint-config/.

	python     Runs pytest, Ruff, the tool's format check, mypy and the tool's own check of its source and tests in py/.
	rust       Runs cargo fmt --check, Clippy with warnings as errors and cargo test in rust/, and runs only when -Only names it.

	The release gate also runs the package smoke tests, the Roslyn and .NET 8 floors, and the tests on Windows, Linux and macOS,
	which need its runners.

.PARAMETER Only
	The parts to run, such as `-Only dotnet,js`. The default omits rule-states, soak, rust, js-build and js-compat.

.PARAMETER Soak
	The number of seeds for the seeded tests. The exhaustive rule matrices and the truncation sweep each run once.
	With a count, the soak part runs after the dotnet part.

.PARAMETER Version
	The release version to build, test and pack, such as 1.0.0-rc.1.

.PARAMETER Rebuild
	Disables incremental builds of the solution, as the release gate does.

.PARAMETER PinnedRoslyn
	Runs the roslyn part with the pins in dotnet/Directory.Packages.props instead of querying nuget.org.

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

	[string] $Python,

	[string] $Version,

	[switch] $Rebuild,

	[switch] $PinnedRoslyn
)

# The error preference stays Continue: each exit code is checked below,
# and under Stop, Windows PowerShell would end the run at a line a tool writes to a redirected error stream.
$ErrorActionPreference = 'Continue'

Set-StrictMode -Version Latest

$parts = @(
	'dotnet', 'matrix', 'rule-states', 'soak', 'format', 'release', 'survey', 'pack', 'roslyn', 'audit'
	'prose', 'js', 'js-build', 'js-compat', 'stylelint', 'site', 'python', 'rust'
)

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
	$selected = @($parts | Where-Object { $_ -notin 'rule-states', 'soak', 'rust', 'js-build', 'js-compat' })
}

if ($Soak -gt 0 -and $selected -notcontains 'soak') {
	$selected += 'soak'
}

if ($selected -contains 'js-compat' -and $selected.Count -ne 1) {
	Write-Host 'Run js-compat alone so another part cannot replace the installed ESLint.' -ForegroundColor Red
	exit 1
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
$solution = 'Nickelony.Stanza.slnx'
$analyzers = 'tests/Nickelony.Stanza.Analyzers.Tests'
$outsideMatrix = 'TestCategory!=Matrix'
$versionProperty = @()

if ($Version) {
	$validated = & (Join-Path $scripts 'Get-ReleaseVersion.ps1') -Tag "v$Version"
	$versionProperty = @("-p:Version=$validated")
}

# Porcelain v2 includes the staged object IDs. A file already changed or untracked can change again
# without changing its status, so those records also carry a digest of the file on disk.
function Read-Checkout {
	$ErrorActionPreference = 'Stop'
	$start = [System.Diagnostics.ProcessStartInfo]::new()
	$start.FileName = 'git'
	$start.Arguments = '-c color.ui=never --no-optional-locks status --porcelain=v2 -z --no-renames --untracked-files=all'
	$start.WorkingDirectory = $root
	$start.UseShellExecute = $false
	$start.RedirectStandardOutput = $true

	# The PowerShell pipeline splits even NUL-delimited paths on line breaks and can lose non-ASCII letters.
	$start.StandardOutputEncoding = [System.Text.UTF8Encoding]::new($false, $true)
	$git = [System.Diagnostics.Process]::Start($start)

	try {
		$status = $git.StandardOutput.ReadToEnd()
		$git.WaitForExit()

		if ($git.ExitCode -ne 0) {
			throw "git status failed with exit code $($git.ExitCode)."
		}
	}
	finally {
		$git.Dispose()
	}

	if ($env:GITHUB_ACTIONS -eq 'true' -and $status.Length -ne 0) {
		git -C $root -c color.ui=never --no-optional-locks status --short --untracked-files=all | Out-Host
		return $status
	}

	$snapshot = [System.Text.StringBuilder]::new($status)

	foreach ($record in $status.Split([char] 0)) {
		if (-not $record) {
			continue
		}

		# The last field, the path, can itself contain spaces. A nested repository can appear as a directory.
		$count = switch ($record[0]) {
			'1' { 9 }
			'u' { 11 }
			'?' { 2 }
			default { throw 'Unexpected git status record.' }
		}

		$fields = $record -split ' ', $count
		# A deleted path can now lie under a link in place of a directory.
		if (($count -eq 9 -and $fields[5] -eq '000000') -or ($count -eq 11 -and $fields[6] -eq '000000')) {
			continue
		}

		$file = [System.IO.FileInfo]::new([System.IO.Path]::Combine($root, $fields[-1]))

		if ($file.Attributes -band [System.IO.FileAttributes]::ReparsePoint) {
			# Read the link itself, never the file it points to.
			$hash = if ($file.PSObject.Properties['LinkTarget']) { $file.LinkTarget } else { (Get-Item -LiteralPath $file.FullName -Force).Target }
		}
		elseif ($file.Attributes -band [System.IO.FileAttributes]::Directory) {
			continue
		}
		else {
			$stream = $file.OpenRead()

			try {
				$hash = (Get-FileHash -InputStream $stream).Hash
			}
			finally {
				$stream.Dispose()
			}
		}

		$null = $snapshot.Append($hash).Append([char] 0)
	}

	return $snapshot.ToString()
}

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
		$options = $versionProperty

		if ($Rebuild) {
			$options += '--no-incremental'
		}

		Invoke-Step 'Build the solution in Release' 'dotnet' { dotnet build $solution -c Release @options }
	}
}

function Invoke-NpmInstall {
	param([string] $Directory)

	Assert-Command 'npm' 'Install the Node.js that site/.node-version names.'
	Invoke-Once "npm $Directory" { Invoke-Step "Install the packages of $Directory" $Directory { npm ci } }
}

function Invoke-JsBuild {
	if ($selected -notcontains 'js-compat') {
		Invoke-NpmInstall 'js/eslint-plugin'
	}
	else {
		Assert-Command 'npm' 'Install the plugin dependencies and the ESLint version to test first.'
	}

	Invoke-Once 'js' { Invoke-Step 'Build js/eslint-plugin' 'js/eslint-plugin' { npm run build } }
}

function Invoke-Tests {
	param(
		[string] $Name,
		[string] $Target,
		[string] $Filter,
		[string[]] $Options = @(),
		[switch] $SoakRun,
		[switch] $RuleStates
	)

	# Each run checks only its own results, even when another checkout or process runs the same tests.
	$output = Join-Path $results ([guid]::NewGuid().ToString('N'))
	$all = @('test', $Target, '-c', 'Release') + $versionProperty + $Options

	if ($script:built.ContainsKey('solution') -and $part -ne 'roslyn') {
		$all += '--no-build'
	}

	$all += '--filter', $Filter, '--logger', 'trx', '--results-directory', $output

	if ($Filter -eq $outsideMatrix) {
		# Only this test host gets the marker path. A partial run cannot judge rule coverage.
		$null = [System.IO.Directory]::CreateDirectory($output)
		$all += '--environment', "STANZA_RULE_COVERAGE_RESULTS=$output"
	}

	if ($Target -eq $analyzers) {
		$all += '--', 'RunConfiguration.TreatNoTestsAsError=true'
	}

	Invoke-Step $Name 'dotnet' { dotnet @all }
	Invoke-Step 'Check the skipped tests' '.' {
		& (Join-Path $scripts 'Assert-ExpectedSkips.ps1') -Results $output -Soak:$SoakRun -RuleStates:$RuleStates
	} -Throws

	if ($Filter -eq $outsideMatrix) {
		Invoke-Step 'Check the rule coverage verdict' '.' {
			& (Join-Path $scripts 'Assert-RuleCoverage.ps1') -Results $output
		} -Throws
	}
}

$before = Read-Checkout
$dirtyStart = $env:GITHUB_ACTIONS -eq 'true' -and $before.Length -ne 0

if ($dirtyStart) {
	Write-Host 'The checkout must be clean in GitHub Actions.' -ForegroundColor Red

	# CI runs the format check even when a failed build has left changes behind.
	if ($selected.Count -ne 1 -or $selected[0] -ne 'format') {
		exit 1
	}
}

foreach ($part in $parts) {
	if ($selected -notcontains $part) {
		continue
	}

	switch ($part) {
		'dotnet' {
			Invoke-SolutionBuild
			Invoke-Tests 'Test the solution' $solution $outsideMatrix
		}

		'matrix' {
			Invoke-Tests 'Test the rule matrix' $analyzers 'TestCategory=Matrix'
		}

		{ $_ -in 'rule-states', 'soak' } {
			if ($part -eq 'soak') {
				Invoke-SolutionBuild
			}

			# A positive count makes RuleStates exhaustive even when the filter leaves out the seeded tests.
			$previous = $env:STANZA_SOAK_SEEDS
			$env:STANZA_SOAK_SEEDS = if ($part -eq 'soak') { "$Soak" } else { '1' }

			try {
				if ($part -eq 'soak') {
					Invoke-Tests "Run the soak with $Soak seeds" $solution 'TestCategory=Soak|TestCategory=RuleStates' -SoakRun -RuleStates
				}
				else {
					Invoke-Tests 'Test all rule states' $analyzers 'TestCategory=RuleStates' -RuleStates
				}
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
			Invoke-Step 'Test the verification script' '.' { & (Join-Path $scripts 'Test-VerifyScript.ps1') } -Throws
		}

		'survey' {
			Invoke-Step 'Test the survey script' '.' { & (Join-Path $scripts 'Test-SurveyScript.ps1') } -Throws
		}

		'pack' {
			Invoke-SolutionBuild

			Invoke-Step 'Pack the solution' 'dotnet' {
				# Clear only the packages this gate writes. A stale package could pass the set check or reach the upload.
				if (Test-Path -LiteralPath artifacts) {
					$feed = Get-Item -LiteralPath artifacts -Force -ErrorAction Stop

					if ($feed.Attributes -band [System.IO.FileAttributes]::ReparsePoint) {
						throw 'The pack directory dotnet/artifacts must not be a link.'
					}

					. (Join-Path $scripts 'Get-PackagePattern.ps1')
					$files = Get-ChildItem -LiteralPath artifacts -Filter *.nupkg -File -Force -ErrorAction Stop

					foreach ($id in (Get-Content -LiteralPath (Join-Path $scripts 'package-ids.txt') -ErrorAction Stop)) {
						$pattern = Get-PackagePattern $id.Trim()

						foreach ($file in ($files | Where-Object { $_.Name -match $pattern })) {
							Remove-Item -LiteralPath $file.FullName -Force -ErrorAction Stop
						}
					}
				}

				dotnet pack $solution -c Release --no-build -o artifacts @versionProperty
			}

			Invoke-Step 'Check the packages' 'dotnet' { & (Join-Path $scripts 'Test-Packages.ps1') -Directory artifacts } -Throws
		}

		'roslyn' {
			$options = @('-p:StanzaNewestRoslyn=true')

			if (-not $PinnedRoslyn) {
				$newest = & (Join-Path $scripts 'Find-NewestRoslyn.ps1')
				$options += "-p:StanzaNewestRoslynVersion=$($newest.Roslyn)", "-p:StanzaNewestCompositionVersion=$($newest.Composition)"
			}

			Invoke-Tests 'Test the analyzers on the newer Roslyn' $analyzers $outsideMatrix -Options $options
		}

		# The forced restore also takes the test project back from the newer Roslyn of the part above.
		'audit' {
			Invoke-Step 'Audit the packages' 'dotnet' { dotnet restore $solution --force -p:StanzaAuditStrict=true }
		}

		'prose' {
			Assert-Command 'vale' 'Install Vale from https://vale.sh/docs/install.'
			Invoke-Step 'Check the prose' '.' { vale '--glob=!**/{bin,obj,artifacts}/**' . }
		}

		'js-build' {
			Invoke-JsBuild
		}

		{ $_ -in 'js', 'js-compat' } {
			Invoke-JsBuild
			$runs = @('typecheck', 'test')

			if ($part -eq 'js') {
				$runs += 'format:check', 'lint'
			}

			foreach ($run in $runs) {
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
					'the format check' = @('-m', 'nickelony_stanza', 'format', '--check', '.')
					'mypy' = @('-m', 'mypy')
					'the check of the source' = @('-m', 'nickelony_stanza', 'check', 'src')
					'the check of the tests' = @('-m', 'nickelony_stanza', 'check', 'tests')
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

		'rust' {
			Assert-Command 'cargo' 'Install Rust through rustup, which reads the toolchain that rust/rust-toolchain.toml pins.'

			$checks = [ordered]@{
				'cargo fmt --check' = @('fmt', '--check')
				'cargo clippy' = @('clippy', '--workspace', '--all-targets', '--', '-D', 'warnings')
				'cargo test' = @('test', '--workspace')
			}

			foreach ($check in $checks.Keys) {
				$arguments = $checks[$check]
				Invoke-Step "Run $check in rust" 'rust' { cargo @arguments }
			}
		}
	}
}

if ($dirtyStart) {
	exit 1
}

if (-not [string]::Equals($before, (Read-Checkout))) {
	Write-Host 'Verification changed the checkout. Run git status --short to see the changes.' -ForegroundColor Red
	exit 1
}

Write-Host "Every part passed: $($selected -join ', ')." -ForegroundColor Green
exit 0
