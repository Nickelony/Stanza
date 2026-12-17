#Requires -Version 5.1

# The fixtures run the real gate selector in a separate checkout with stand-ins for the tools it would install or run.
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$temp = Join-Path ([System.IO.Path]::GetTempPath()) "stanza-verify-$([guid]::NewGuid())"
$verify = Join-Path $temp 'verify.ps1'
$fixture = Join-Path $temp '-[draft] notes'
$calls = [System.Collections.Generic.List[string]]::new()
$directories = 'js/eslint-plugin', 'js/stylelint-config', 'site'
$actions = $env:GITHUB_ACTIONS

# The analyzer families count followed places alongside their findings, including the declaration runs of the survey fixture.
$workflow = Get-Content -Raw -LiteralPath (Join-Path $root '.github/workflows/survey.yml')
$paths = [regex]::Match($workflow, '(?m)^  pull_request:\r?\n    paths:\r?\n(?:      - .+\n)+').Value -split '\r?\n'

if ($paths -cnotcontains "      - 'dotnet/src/Nickelony.Stanza.Analyzers/**/*.cs'") {
	throw 'The survey fixtures must run on changes to the analyzers that count followed places in nested directories.'
}

# Run the wrapper with both tools under its own control. A crashed child can return a negative status on Windows.
& {
	function dotnet {
		if ($args[0] -eq 'build') { $global:LASTEXITCODE = 0 }
		elseif ($args[2] -like '*.Format.csproj') { $global:LASTEXITCODE = $first }
		elseif ($args[2] -like '*.Markup.csproj') { $global:LASTEXITCODE = $second }
		else { throw "Unexpected dotnet command $args." }
	}

	foreach ($case in @(@(0, 0, 0), @(1, 0, 1), @(0, 2, 2), @(-1073741819, 0, 2), @(0, -1073741819, 2), @(3, 1, 2))) {
		$first, $second, $expected = $case
		& (Join-Path $root 'dotnet/format.ps1') -Check

		if ($LASTEXITCODE -ne $expected) {
			throw "format.ps1 -Check returned $LASTEXITCODE for $first and $second. Expected $expected."
		}
	}
}

function Invoke-TestNpm {
	$calls.Add("$(Split-Path -Leaf $PWD.Path) $args")
}

function Invoke-TestPython {
	if ($PWD.Path -ne $pythonDirectory -or $args -match '\s') {
		throw 'The Python checks must run in py/ with separate arguments.'
	}

	$calls.Add($args -join ' ')

	if ($calls[-1] -eq '-m mypy') {
		$global:LASTEXITCODE = $mypyResult
	}
}

function Invoke-TestVale {
	[System.IO.File]::WriteAllText($fixture, $contents)
	$global:LASTEXITCODE = $result
}

function Invoke-TestNuGet([string] $Uri) {
	switch -Wildcard ($Uri) {
		'*/microsoft.codeanalysis.csharp/index.json' {
			return '{"items":[{"items":[{"catalogEntry":{"version":"5.9.0"}}]},{"@id":"https://example.org/page"}]}' | ConvertFrom-Json
		}
		'https://example.org/page' {
			if ($failure -eq 'page') {
				throw 'Missing NuGet page.'
			}

			return '{"items":[{"catalogEntry":{"version":"5.10.0+build-1","listed":true}},{"catalogEntry":{"version":"6.0.0","listed":false}}]}' |
				ConvertFrom-Json
		}
		'*/system.composition/index.json' {
			if ($failure -eq 'stable') {
				return '{"items":[{"items":[{"catalogEntry":{"version":"11.0.0-pre.1"}}]}]}' | ConvertFrom-Json
			}

			return '{"items":[{"items":[{"catalogEntry":{"version":"11.0.0-pre.1"}},{"catalogEntry":{"version":"10.0.3"}}]}]}' |
				ConvertFrom-Json
		}
		default { throw "Unexpected NuGet request to $Uri." }
	}
}

function Invoke-TestDotnet {
	if ($PWD.Path -ne $dotnetDirectory) {
		throw "dotnet ran outside dotnet/ in $PWD."
	}

	$calls.Add($args -join ' ')

	if ($failure -eq $args[0]) {
		$global:LASTEXITCODE = 29
		return
	}

	if ($args[0] -eq 'pack') {
		foreach ($id in $packageIds) {
			Set-Content -LiteralPath "artifacts/$id.1.2.3-rc.4.nupkg" -Value 'fixture'
		}
	}

	if ($args[0] -ne 'test') {
		return
	}

	$directory = $args[[array]::IndexOf($args, '--results-directory') + 1]
	if ($args -contains 'TestCategory!=Matrix') {
		if ($args[[array]::IndexOf($args, '--environment') + 1] -ne "STANZA_RULE_COVERAGE_RESULTS=$directory") {
			throw 'A run outside Matrix must request a verdict in its own results directory.'
		}

		if (Get-ChildItem -LiteralPath $directory -Force -ErrorAction Stop) {
			throw 'The test results directory must start empty.'
		}

		$marker = Join-Path $directory 'rule-coverage.txt'

		if ($failure -eq 'skipped') {
			[System.IO.File]::WriteAllText($marker, 'skipped because Tests.Sample did not finish')
		}
		elseif ($failure -ne 'missing') {
			[System.IO.File]::WriteAllText($marker, 'judged 2 runs')
		}
	}
	else {
		if ($args -like 'STANZA_RULE_COVERAGE_RESULTS=*') {
			throw 'A partial run cannot check rule coverage.'
		}

		$null = New-Item -ItemType Directory -Path $directory -ErrorAction Stop
	}

	$categories = @()

	if ($args -contains 'TestCategory=RuleStates') {
		if ($env:STANZA_SOAK_SEEDS -ne '1') {
			throw 'The scheduled run must cover every combination.'
		}

		if ($failure -ne 'category') {
			$categories += 'RuleStates'
		}
	}
	elseif ($args -contains 'TestCategory=Soak|TestCategory=RuleStates') {
		if ($env:STANZA_SOAK_SEEDS -ne '17') {
			throw 'The soak lost its seed count.'
		}

		$categories += 'Soak', 'RuleStates'
	}
	elseif ($args -contains 'tests/Nickelony.Stanza.Packages.Tests') {
		if ($args -notcontains "STANZA_PACKAGE_DIRECTORY=$feedDirectory") {
			throw 'The package tests must read the pack output.'
		}

		$categories += 'PackageLayout', 'PackageConsumer'
	}

	$outcome = if ($failure -eq 'skip') { 'NotExecuted' } else { 'Passed' }
	$items = foreach ($category in $categories) {
		'<TestCategoryItem TestCategory="{0}" />' -f $category
	}

	Set-Content -LiteralPath (Join-Path $directory 'results.trx') -Value @"
<TestRun>
	<UnitTest id="fixture" name="Sample"><TestMethod className="Tests" />$items</UnitTest>
	<UnitTestResult testId="fixture" outcome="$outcome" />
</TestRun>
"@
}

Set-Alias -Name dotnet -Value Invoke-TestDotnet
Set-Alias -Name Invoke-RestMethod -Value Invoke-TestNuGet
Set-Alias -Name npm -Value Invoke-TestNpm
Set-Alias -Name python -Value Invoke-TestPython
Set-Alias -Name vale -Value Invoke-TestVale

try {
	$env:GITHUB_ACTIONS = $null
	$null = New-Item -ItemType Directory -Path $temp
	Copy-Item -LiteralPath (Join-Path $root 'verify.ps1') -Destination $verify
	git init --quiet -- $temp

	if ($LASTEXITCODE -ne 0) {
		throw 'Could not create the fixture repository.'
	}

	# Each Windows consumer must select ZA0017 before its first build, including the compiler floor check.
	$release = Get-Content -Raw -LiteralPath (Join-Path $root '.github/workflows/verify.yml')
	$consumers = @($release -split '(?m)^      - name:' | Where-Object { $_.Contains("if (`$build -notmatch 'warning ZA0017')") })

	if ($consumers.Count -ne 2) {
		throw 'Both Windows consumer builds must require a ZA0017 warning.'
	}

	$sample = '& (Join-Path $env:GITHUB_WORKSPACE ''.github/scripts/Write-AnalyzerSample.ps1'') -Directory Consumer'

	foreach ($step in $consumers) {
		$parts = $step -split '\$build = dotnet build', 2
		$setup = $parts[0] -split '\r?\n' | ForEach-Object { $_.Trim() }

		if ($parts.Count -ne 2 -or $setup -cnotcontains $sample) {
			throw 'The Windows consumer must use the analyzer sample before building.'
		}
	}

	& (Join-Path $PSScriptRoot 'Write-AnalyzerSample.ps1') -Directory $temp
	$config = Get-Content -LiteralPath (Join-Path $temp '.editorconfig')

	if ($config -cnotcontains 'dotnet_diagnostic.ZA0017.severity = warning') {
		throw 'The analyzer sample must enable ZA0017 as a build warning.'
	}

	foreach ($directory in $directories) {
		$null = New-Item -ItemType Directory -Path (Join-Path $temp $directory)
	}

	& $verify -Only js,stylelint,site

	if ($LASTEXITCODE -ne 0) {
		throw 'The npm gates failed on an unchanged checkout.'
	}

	foreach ($directory in $directories) {
		$package = Split-Path -Leaf $directory

		if (@($calls -eq "$package ci").Count -ne 1 -or $calls -notcontains "$package run format:check") {
			throw "The gate must install $package once and check its formatting."
		}

		if ($package -ne 'site') {
			$manifest = Get-Content -Raw -LiteralPath (Join-Path $root "$directory/package.json") | ConvertFrom-Json

			# The format script writes the files, and npm runs the prepack script itself when it packs.
			foreach ($name in ($manifest.scripts.PSObject.Properties.Name -notmatch '^(format|prepack)$')) {
				if (@($calls -eq "$package run $name").Count -ne 1) {
					throw "The gate must run the $name script of $package once."
				}
			}
		}
	}

	$calls.Clear()
	& $verify -Only js-compat

	if ($LASTEXITCODE -ne 0 -or $calls -contains 'eslint-plugin ci' -or $calls -notcontains 'eslint-plugin run test') {
		throw 'The compatibility gate must test the installed ESLint without replacing it.'
	}

	$pythonDirectory = Join-Path $temp 'py'
	$null = New-Item -ItemType Directory -Path $pythonDirectory
	$pythonChecks = @(
		'-m pytest'
		'-m ruff check .'
		'-m nickelony_stanza format --check .'
		'-m mypy'
		'-m nickelony_stanza check src'
		'-m nickelony_stanza check tests'
	)

	$calls.Clear()
	$mypyResult = 0
	& $verify -Only python -Python python

	if ($LASTEXITCODE -ne 0 -or ($calls -join "`n") -cne ($pythonChecks -join "`n")) {
		throw "Unexpected Python checks. Expected $($pythonChecks -join ', '). Got $($calls -join ', ')."
	}

	$calls.Clear()
	$mypyResult = 23
	& $verify -Only python -Python python 6>$null

	if ($LASTEXITCODE -ne $mypyResult -or $calls[-1] -ne '-m mypy') {
		throw 'The Python gate must stop at mypy and return its failure code.'
	}

	$result = 0
	$contents = 'first'
	& $verify -Only prose 6>$null

	if ($LASTEXITCODE -eq 0) {
		throw 'The gate missed a new untracked file.'
	}

	& $verify -Only prose 6>$null

	if ($LASTEXITCODE -ne 0) {
		throw 'The gate rejected an unchanged untracked file.'
	}

	$contents = 'other'
	& $verify -Only prose 6>$null

	if ($LASTEXITCODE -eq 0 -or [System.IO.File]::ReadAllText($fixture) -ne $contents) {
		throw 'The gate must report an edit to an untracked file and leave the edit in place.'
	}

	$result = 17
	$contents = 'failed'
	& $verify -Only prose 6>$null

	if ($LASTEXITCODE -ne $result) {
		throw 'A checkout change hid the failing command.'
	}

	$dotnetDirectory = Join-Path $temp 'dotnet'
	$feedDirectory = Join-Path $dotnetDirectory 'artifacts'
	$helpers = Join-Path $temp '.github/scripts'
	$null = New-Item -ItemType Directory -Path $feedDirectory, $helpers
	Copy-Item -LiteralPath (Join-Path $root '.gitignore') -Destination $temp

	foreach ($helper in @(
		'Assert-ExpectedSkips.ps1', 'Assert-RuleCoverage.ps1', 'Assert-PackageSet.ps1', 'Get-PackagePattern.ps1', 'package-ids.txt'
		'Test-Packages.ps1', 'Find-NewestRoslyn.ps1', 'Get-ReleaseVersion.ps1'
	)) {
		Copy-Item -LiteralPath (Join-Path $PSScriptRoot $helper) -Destination $helpers
	}

	# Only the final assertion report runs here. The Survey workflow builds the fixture solutions.
	$survey = Get-Content -Raw -LiteralPath (Join-Path $PSScriptRoot 'Test-SurveyScript.ps1')
	$report = [scriptblock]::Create($survey).Ast.EndBlock.Statements |
		Where-Object { $_ -is [System.Management.Automation.Language.FunctionDefinitionAst] -and $_.Name -eq 'Complete-Checks' }
	Set-Content -LiteralPath (Join-Path $helpers 'Test-SurveyScript.ps1') -Value @(
		'$checks = 1'
		'$failures = @("survey assertion fixture")'
		$report.Extent.Text
		'Complete-Checks'
	)

	$message = (& $verify -Only survey 6>&1) -join ' '

	if ($LASTEXITCODE -eq 0 -or $message -notlike '*survey assertion fixture*') {
		throw "A failed survey assertion must reach the caller. Got $message."
	}

	# The fixture checkout has untracked files, as a failed build can leave on a runner.
	Set-Content -LiteralPath (Join-Path $dotnetDirectory 'format.ps1') -Value @(
		'param([switch] $Check)'
		'$calls.Add("format $Check")'
		'exit $formatResult'
	)

	$env:GITHUB_ACTIONS = 'true'
	$formatResult = 0
	$calls.Clear()
	& $verify -Only format 6>$null

	if ($LASTEXITCODE -eq 0 -or ($calls -join ',') -ne 'format True') {
		throw 'A dirty runner must still check formatting and fail.'
	}

	$formatResult = 17
	& $verify -Only format 6>$null

	if ($LASTEXITCODE -ne $formatResult) {
		throw 'A dirty runner must keep the failure code of the format check.'
	}

	$calls.Clear()
	& $verify -Only dotnet,format 6>$null

	if ($LASTEXITCODE -eq 0 -or $calls.Count -ne 0) {
		throw 'A dirty runner must stop before the build.'
	}

	$env:GITHUB_ACTIONS = $null
	$packageIds = @(Get-Content -LiteralPath (Join-Path $helpers 'package-ids.txt'))
	$stale = Join-Path $feedDirectory "$($packageIds[0]).0.0.1.nupkg"
	$keep = Join-Path $feedDirectory 'unrelated.txt'
	Set-Content -LiteralPath $stale, $keep -Value 'fixture'
	$failure = ''
	$calls.Clear()
	& $verify -Only dotnet,pack -Rebuild -Version '1.2.3-rc.4'

	if ($LASTEXITCODE -ne 0 -or $calls.Count -ne 4 -or $calls[0] -notlike 'build *--no-incremental*' -or
		$calls[1] -notlike 'test *--no-build *--filter TestCategory!=Matrix *' -or $calls[2] -notlike 'pack *--no-build *' -or
		@($calls -match ' -p:Version=1\.2\.3-rc\.4( |$)').Count -ne 3 -or (Test-Path -LiteralPath $stale) -or -not (Test-Path -LiteralPath $keep)) {
		throw "The gate must test and pack one versioned build, then check the packages. Got $($calls -join ', ')."
	}

	$calls.Clear()
	& $verify -Only pack

	if ($LASTEXITCODE -ne 0 -or $calls.Count -ne 3 -or $calls[0] -notlike 'build *' -or $calls -match ' -p:Version=') {
		throw 'Packing alone must build the solution with its default version.'
	}

	$calls.Clear()

	try {
		& $verify -Only pack -Version '1.2.3;Other=true'
		throw 'An invalid release version reached the build.'
	}
	catch {
		if ($calls.Count -ne 0 -or $_.Exception.Message -notlike '*not a v-prefixed version*') {
			throw
		}
	}

	& $verify -Only matrix -Version '1.2.3'

	if ($LASTEXITCODE -ne 0 -or $calls.Count -ne 1 -or $calls[0] -notlike 'test *-p:Version=1.2.3 *--filter TestCategory=Matrix * -- RunConfiguration.TreatNoTestsAsError=true') {
		throw 'The matrix must build the requested version and reject an empty run.'
	}

	$seeds = $env:STANZA_SOAK_SEEDS
	$calls.Clear()
	& $verify -Only rule-states

	if ($LASTEXITCODE -ne 0 -or $calls.Count -ne 1 -or $calls[0] -notlike 'test *--filter TestCategory=RuleStates *' -or
		$env:STANZA_SOAK_SEEDS -ne $seeds) {
		throw 'The scheduled run must select only RuleStates and restore the seed count.'
	}

	& $verify -Only soak -Soak 17

	if ($LASTEXITCODE -ne 0 -or $calls[-1] -notlike 'test *--filter TestCategory=Soak|TestCategory=RuleStates *' -or
		$env:STANZA_SOAK_SEEDS -ne $seeds) {
		throw 'The soak must include the seeded tests and restore the seed count.'
	}

	$calls.Clear()
	& $verify -Only dotnet,roslyn

	if ($LASTEXITCODE -ne 0 -or $calls.Count -ne 3 -or $calls[1] -notlike 'test *--no-build *' -or $calls[2] -like '*--no-build*') {
		throw 'The Roslyn gate must rebuild the analyzer tests after the solution run.'
	}

	if ($calls[-1] -notlike 'test *-p:StanzaNewestRoslyn=true *-p:StanzaNewestRoslynVersion=5.10.0 *' -or
		$calls[-1] -notlike '*-p:StanzaNewestCompositionVersion=10.0.3 *--filter TestCategory!=Matrix *') {
		throw 'The Roslyn gate must pass the newest listed stable versions to the analyzer tests.'
	}

	foreach ($failure in 'page', 'stable') {
		$calls.Clear()

		try {
			& $verify -Only roslyn
			throw 'The failed lookup did not stop the gate.'
		}
		catch {
			if ($calls.Count -ne 0 -or $_.Exception.Message -notmatch 'Missing NuGet page|lists no stable version') {
				throw
			}
		}
	}

	& $verify -Only roslyn -PinnedRoslyn

	if ($LASTEXITCODE -ne 0 -or $calls[-1] -match 'Version=') {
		throw 'The pinned run must leave the version properties to Directory.Packages.props.'
	}

	foreach ($failure in 'missing', 'skipped') {
		foreach ($gate in 'dotnet', 'roslyn') {
			& $verify -Only $gate 6>$null

			if ($LASTEXITCODE -eq 0) {
				throw "The $gate gate accepted a $failure rule coverage verdict."
			}
		}
	}

	$failure = 'category'
	& $verify -Only rule-states 6>$null

	if ($LASTEXITCODE -eq 0) {
		throw 'The scheduled run accepted no passing RuleStates test.'
	}

	$failure = 'skip'
	& $verify -Only matrix 6>$null

	if ($LASTEXITCODE -eq 0) {
		throw 'The matrix accepted an unexpected skip.'
	}

	$failure = 'test'
	$calls.Clear()
	& $verify -Only dotnet,pack 6>$null

	if ($LASTEXITCODE -ne 29 -or $calls.Count -ne 2) {
		throw 'A failed test must stop the pack and return its exit code.'
	}

	$global:LASTEXITCODE = 0
}
finally {
	$env:GITHUB_ACTIONS = $actions
	Remove-Item -LiteralPath $temp -Force -Recurse
}
