#Requires -Version 5.1

<#
.SYNOPSIS
	Fails on an unexpected skip or a required category without a passing test.

.DESCRIPTION
	Reads the .trx files of a `dotnet test --logger trx` run.
	A test skips by design when it raises ExpectedSkip.Skip, as the soak and C# 14 tests do,
	or when its own [OSCondition] leaves it out on this system.
	Any other skip, such as a test that cannot make a link or deny a directory here, fails the run,
	because that test would otherwise prove nothing and say so nowhere.

.PARAMETER Results
	The directory the run wrote its .trx files to.

.PARAMETER Soak
	Requires a passing test and no skips in the Soak category.

.PARAMETER RuleStates
	Requires a passing test and no skips in the RuleStates category.

.PARAMETER Packages
	Requires a passing test and no skips in each of PackageLayout and PackageConsumer.

.EXAMPLE
	./.github/scripts/Assert-ExpectedSkips.ps1 -Results $env:RUNNER_TEMP/test-results
#>
[CmdletBinding()]
param(
	[Parameter(Mandatory = $true)]
	[string] $Results,

	[switch] $Soak,

	[switch] $RuleStates,

	[switch] $Packages
)

$ErrorActionPreference = 'Stop'

Set-StrictMode -Version Latest

# The text ExpectedSkip.Skip writes in dotnet/tests/Shared; a drift makes every soak and C# 14 skip fail here, so it cannot go unseen.
$marker = 'Expected skip:'

# What MSTest writes for a test its [OSCondition] leaves out.
$operatingSystem = '^Test is (only |not )?supported on '

$files = @(Get-ChildItem -LiteralPath $Results -Filter *.trx -File -Recurse)

if ($files.Count -eq 0) {
	throw "$Results holds no .trx file, so the skips of the run cannot be read."
}

$skipped = 0
$required = @{}

if ($Soak) {
	$required['Soak'] = $false
}

if ($RuleStates) {
	$required['RuleStates'] = $false
}

if ($Packages) {
	$required['PackageLayout'] = $false
	$required['PackageConsumer'] = $false
}

$unexpected = @()

foreach ($file in $files) {
	$document = New-Object System.Xml.XmlDocument
	$document.Load($file.FullName)

	$tests = @{}

	foreach ($test in $document.GetElementsByTagName('UnitTest')) {
		$method = $test.GetElementsByTagName('TestMethod')[0]

		$tests[$test.GetAttribute('id')] = [pscustomobject]@{
			Name = "$($method.GetAttribute('className')).$($test.GetAttribute('name'))"
			Categories = @($test.GetElementsByTagName('TestCategoryItem') | ForEach-Object { $_.GetAttribute('TestCategory') })
		}
	}

	foreach ($result in $document.GetElementsByTagName('UnitTestResult')) {
		$test = $tests[$result.GetAttribute('testId')]

		if (-not $test) {
			$test = [pscustomobject]@{ Name = $result.GetAttribute('testName'); Categories = @() }
		}

		$outcome = $result.GetAttribute('outcome')

		if ($outcome -eq 'Passed') {
			foreach ($category in $test.Categories) {
				if ($required.ContainsKey($category)) {
					$required[$category] = $true
				}
			}

			continue
		}

		if ($outcome -notin 'NotExecuted', 'Inconclusive') {
			continue
		}

		$skipped++

		$node = $result.GetElementsByTagName('Message') | Select-Object -First 1
		$message = if ($node) { $node.InnerText } else { '' }
		$byDesign = $message.Contains($marker) -or $message -match $operatingSystem

		foreach ($category in $test.Categories) {
			if ($required.ContainsKey($category)) {
				$byDesign = $false
			}
		}

		if (-not $byDesign) {
			$unexpected += "$($test.Name): $(($message -split "`r?`n")[0])"
		}
	}
}

Write-Host "Read $($files.Count) result file(s): $skipped test(s) skipped, $($unexpected.Count) unexpected."

if ($unexpected.Count -gt 0) {
	throw "Unexpected skips in this run:`n  $($unexpected -join "`n  ")"
}

foreach ($category in $required.Keys) {
	if (-not $required[$category]) {
		throw "No test of the $category category passed."
	}
}
