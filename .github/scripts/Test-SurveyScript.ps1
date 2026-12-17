#Requires -Version 5.1
<#
.SYNOPSIS
	Tests dotnet/survey.ps1: its reading of an error log, a survey of a fixture solution and a check of a fixture repository.

.DESCRIPTION
	- The functions that read the error logs and write the file run on error logs written by hand.
	  The files the analyzers read, the followed counts and the receivers, which the analyzers report only with `stanza_survey = true`,
	  are in the message text.

	- The table of settings that pick a variant is compared with the option pages, and the builds and the counts of those settings
	  run on error logs written by hand.

	- The script surveys a small solution of a fixture directory, which packs the analyzers from this repository into a temporary feed,
	  and the file it writes holds the counts of hand-counted code. No file of the fixture changes, and the temporary files are gone,
	  after a run that fails too.

	- Another fixture follows a value other than the default for several settings, and the file it yields counts those values as followed.

	- The check runs on a fixture repository twice: with a stand-in for stanza-format that records how it was called,
	  and with the stanza-format of this repository, whose result is counted by hand.
	  It also refuses a directory outside git and a working tree with uncommitted code, and leaves no worktree or branch behind after a failure.

	It changes nothing in this repository, and removes the analyzer version it packed from the NuGet cache.
	Fails with every check that did not hold, and exits non-zero.

.PARAMETER UnitOnly
	Runs the checks that need no SDK, package or formatter.

.PARAMETER Package
	A directory that holds the Nickelony.Stanza.Analyzers package to survey with, and its version is read from the file name.
	By default the test packs the analyzers of this repository.

.PARAMETER FormatTool
	The built Nickelony.Stanza.Format.dll the check runs. By default the test builds the tool of this repository in Release.

.EXAMPLE
	./.github/scripts/Test-SurveyScript.ps1
#>
[CmdletBinding()]
param(
	[string] $Package,

	[string] $FormatTool,

	[switch] $UnitOnly
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
$survey = Join-Path $root 'dotnet/survey.ps1'
$shell = (Get-Process -Id $PID).Path
$utf8 = New-Object System.Text.UTF8Encoding($false)

$failures = New-Object System.Collections.Generic.List[string]
$checks = 0

function Assert-Check {
	param(
		[bool] $Condition,

		[string] $Message
	)

	$script:checks++

	if (-not $Condition) {
		$script:failures.Add($Message)
	}
}

function Complete-Checks {
	if ($failures.Count -gt 0) {
		throw "$($failures.Count) of $checks survey script checks failed:`n  $($failures -join "`n  ")"
	}

	Write-Host "All $checks survey script checks passed."
}

function Write-TestFile {
	param(
		[string] $Path,

		[string] $Text
	)

	$null = New-Item -ItemType Directory -Force -Path (Split-Path -Parent $Path)

	# A file ends with a line feed, so an edit that appends a line changes no line that is already there.
	$content = $Text.Replace("`r`n", "`n")

	if (-not $content.EndsWith("`n")) {
		$content += "`n"
	}

	[System.IO.File]::WriteAllText($Path, $content, $utf8)
}

# The temp directories a run of the script leaves behind are the ones it names with these prefixes.
function Get-ScriptTempDirectory {
	return @(Get-ChildItem -LiteralPath ([System.IO.Path]::GetTempPath()) -Directory | Where-Object { $_.Name -like 'stanza-survey-*' -or $_.Name -like 'stanza-check-*' } | ForEach-Object { $_.FullName })
}

function Get-FileSnapshot {
	param([string] $Directory)

	$lines = foreach ($file in (Get-ChildItem -LiteralPath $Directory -Recurse -File -Force | Where-Object { $_.FullName -notmatch '[\\/](\.git|obj|bin|packages)[\\/]' -and $_.Name -ne 'stanza-survey.json' })) {
		$relative = $file.FullName.Substring($Directory.Length)
		"$relative $((Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash)"
	}

	return @($lines | Sort-Object)
}

# Runs survey.ps1 in a child shell, and returns its exit code and output.
function Invoke-SurveyScript {
	param(
		[string[]] $Arguments,

		[string] $WorkingDirectory
	)

	Push-Location -LiteralPath $WorkingDirectory

	# A refused parameter arrives on the error stream, which Windows PowerShell 5.1 raises as an error under Stop.
	$ErrorActionPreference = 'Continue'

	try {
		$output = @(& $shell -NoProfile -NonInteractive -File $survey @Arguments *>&1 | ForEach-Object { "$_" })
		$exitCode = $LASTEXITCODE
	}
	finally {
		Pop-Location
	}

	return [pscustomobject]@{ ExitCode = $exitCode; Output = ($output -join "`n") }
}

function Invoke-TestGit {
	param(
		[string] $Directory,

		[string[]] $Arguments
	)

	$output = @(& git -C $Directory -c user.name=test -c user.email=test@example.com -c commit.gpgsign=false -c core.autocrlf=false @Arguments)

	if ($LASTEXITCODE -ne 0) {
		throw "git $($Arguments -join ' ') failed in $Directory."
	}

	return $output
}

# ---------------------------------------------------------------------------------------------------------------------
# The script's functions, read from its syntax tree, so the tests call them without running a survey.
# ---------------------------------------------------------------------------------------------------------------------

$errors = $null
$tokens = $null
$tree = [System.Management.Automation.Language.Parser]::ParseFile($survey, [ref] $tokens, [ref] $errors)

if ($errors.Count -gt 0) {
	throw "survey.ps1 does not parse: $($errors[0].Message)"
}

foreach ($statement in $tree.EndBlock.Statements) {
	if ($statement -is [System.Management.Automation.Language.FunctionDefinitionAst] -or $statement -is [System.Management.Automation.Language.AssignmentStatementAst]) {
		. ([scriptblock]::Create($statement.Extent.Text))
	}
}

$work = Join-Path ([System.IO.Path]::GetTempPath()) ('stanza-survey-test-' + [guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $work
$tempBefore = @(Get-ScriptTempDirectory)
$cachedPackage = $null

try {
	# SurveyPairTableGuardTests compares the analyzer pairs in survey.ps1 with the pair table on the docs page.
	$levelIds = @(
		Get-Content -LiteralPath (Join-Path $root 'dotnet/src/Nickelony.Stanza.Analyzers.Package/levels.txt') |
			Where-Object { $_ -match '^(ZA\d{4})\s' } |
			ForEach-Object { ($_ -split '\s+')[0] }
	)

	# -----------------------------------------------------------------------------------------------------------------
	# The reading of error logs
	# -----------------------------------------------------------------------------------------------------------------

	$unitDirectory = Join-Path $work 'unit'
	$fileX = Join-Path $unitDirectory 'src/X.cs'
	$fileY = Join-Path $unitDirectory 'use~it/Y.cs'
	Write-TestFile $fileY "namespace Fixture;"
	$outsideFile = Join-Path $work 'other/Z.cs'

	function New-LogResult {
		param(
			[string] $Rule,

			[string] $Text,

			[string] $File,

			[int] $Line,

			[string] $RawUri
		)

		$ruleProperty = if ($Rule) { "`"ruleId`": `"$Rule`", " } else { '' }

		# A result with no file has no location at all.
		if (-not $File -and -not $RawUri) {
			return "{ $ruleProperty`"level`": `"note`", `"message`": { `"text`": `"$Text`" } }"
		}

		# The constructor reads a rooted path as absolute on every platform, where the [System.Uri] cast reads it as relative on Linux.
		$uri = if ($RawUri) { $RawUri } else { [System.Uri]::new($File).AbsoluteUri }

		return "{ $ruleProperty`"level`": `"note`", `"message`": { `"text`": `"$Text`" }, `"locations`": [ { `"physicalLocation`": { `"artifactLocation`": { `"uri`": `"$uri`" }, `"region`": { `"startLine`": $Line, `"startColumn`": 1, `"endLine`": $Line, `"endColumn`": 2 } } } ] }"
	}

	function New-UnitBuild {
		param(
			[string] $Name,

			[string[]] $Enabled,

			[string[]] $Known,

			[string[]] $Results,

			[string] $Version,

			[string[]] $Disabled = @(),

			[string[]] $Suppressed = @(),

			[string[]] $SuppressedInSource = @()
		)

		$directory = Join-Path $work "unit-$Name"
		$null = New-Item -ItemType Directory -Path (Join-Path $directory 'report'), (Join-Path $directory 'sarif')

		[System.IO.File]::WriteAllLines((Join-Path $directory 'report/rules-p.txt'), $Enabled)

		if ($Version) {
			[System.IO.File]::WriteAllText((Join-Path $directory 'report/version-p.txt'), "$Version`n")
		}

		# The compiler writes isEverSuppressed as a string, with the kinds of suppression beside it: external for configuration and NoWarn, inSource for a #pragma or a SuppressMessage.
		$rules = ($Known | ForEach-Object {
				if ($Suppressed -contains $_) { "{ `"id`": `"$_`", `"properties`": { `"isEverSuppressed`": `"true`", `"suppressionKinds`": [ `"external`" ] } }" }
				elseif ($SuppressedInSource -contains $_) { "{ `"id`": `"$_`", `"properties`": { `"isEverSuppressed`": `"true`", `"suppressionKinds`": [ `"inSource`" ] } }" }
				else { "{ `"id`": `"$_`", `"properties`": { `"isEverSuppressed`": `"false`" } }" }
			}) -join ', '

		# The compiler lists each rule it configured, the enabled ones too, so only `enabled: false` means a rule is off.
		$overrides = (@($Known | ForEach-Object { "{ `"descriptor`": { `"id`": `"$_`" }, `"configuration`": { `"level`": `"note`" } }" }) + @($Disabled | ForEach-Object { "{ `"descriptor`": { `"id`": `"$_`" }, `"configuration`": { `"enabled`": false } }" })) -join ', '
		$log = "{ `"version`": `"2.1.0`", `"runs`": [ { `"tool`": { `"driver`": { `"name`": `"csc`", `"rules`": [ $rules ] } }, `"invocations`": [ { `"executionSuccessful`": true, `"ruleConfigurationOverrides`": [ $overrides ] } ], `"results`": [ $($Results -join ', ') ] } ] }"

		# A second log of the same project, as a second target framework writes, repeats every result.
		[System.IO.File]::WriteAllText((Join-Path $directory 'sarif/P~123~net8.0.sarif'), $log)
		[System.IO.File]::WriteAllText((Join-Path $directory 'sarif/P~123~net9.0.sarif'), $log)

		return $directory
	}

	$counted = New-Object 'System.Collections.Generic.HashSet[string]'
	$null = $counted.Add((ConvertTo-PathKey $fileX))
	$null = $counted.Add((ConvertTo-PathKey $fileY))

	$resultsA = @(
		(New-LogResult 'ZA0001' 'one' $fileX 3)
		(New-LogResult 'ZA0001' 'one' $fileX 9)
		(New-LogResult 'ZA0001' 'one' $outsideFile 4)
		(New-LogResult 'CA1822' 'not a Stanza rule' $fileX 5)
		(New-LogResult 'ZA0101' 'first half' $fileY 7)
		(New-LogResult 'ZA0999' 'unknown to the package' $fileY 8)
		(New-LogResult 'ZA1101' 'a configuration check' $fileY 1)
		(New-LogResult 'ZA1103' 'stanza_survey file' $fileX 1)
		(New-LogResult 'ZA1103' 'stanza_survey file' $fileY 1)
		(New-LogResult '' 'stanza_survey followed ZA0001 5' $fileX 1)
		(New-LogResult '' 'stanza_survey followed ZA0001 7' $fileY 1)
		(New-LogResult '' 'stanza_survey receiver db 100' $fileX 1)
		(New-LogResult '' 'stanza_survey receiver db 50' $fileY 1)
		(New-LogResult '' 'stanza_survey receiver ctx 20' $fileX 1)
		(New-LogResult '' 'stanza_survey receiver ctx.Set 20' $fileX 1)
		(New-LogResult '' 'stanza_survey receiver a 1' $fileX 1)
		(New-LogResult '' 'stanza_survey receiver b 2' $fileX 1)
		(New-LogResult '' 'stanza_survey receiver c 3' $fileX 1)
		(New-LogResult '' 'stanza_survey receiver d 4' $fileX 1)
		(New-LogResult '' 'stanza_survey followed ZA0001 99' $outsideFile 1)
		(New-LogResult '' 'stanza_survey receiver leak 500' $outsideFile 1)
		(New-LogResult '' 'stanza_survey receiver nowhere 500' $null 1)
	)

	# Build B reports one place of the second half, and the same file's receiver count again under another spelling of its address,
	# which must not add up twice.
	$spelled = [System.Uri]::new($fileX).AbsoluteUri -replace 'X\.cs$', '%58.cs'

	$resultsB = @(
		(New-LogResult 'ZA0102' 'second half' $fileX 12)
		(New-LogResult 'ZA1103' 'stanza_survey file' $fileX 1 -RawUri $spelled)
		(New-LogResult 'ZA1103' 'stanza_survey file' $fileY 1)
		(New-LogResult '' 'stanza_survey receiver db 100' $fileX 1 -RawUri $spelled)
	)

	$directoryA = New-UnitBuild -Name 'a' -Enabled @('ZA0001', 'ZA0002', 'ZA0101', 'ZA0999') -Known @('ZA0001', 'ZA0002', 'ZA0101', 'ZA0102', 'CA1822') -Results $resultsA -Version '1.2.3'
	$directoryB = New-UnitBuild -Name 'b' -Enabled @('ZA0102') -Known @('ZA0001', 'ZA0102') -Results $resultsB

	$unitStates = @((Get-SurveyState -Directory $directoryA -Counted $counted), (Get-SurveyState -Directory $directoryB -Counted $counted))
	$merged = Merge-SurveyState $unitStates

	Assert-Check ((($merged.Rules.Keys | Sort-Object) -join ',') -ceq 'ZA0001,ZA0002,ZA0101,ZA0102') "A rule that ran is not exactly the enabled rules the package knows: $(($merged.Rules.Keys | Sort-Object) -join ',')."
	Assert-Check ($merged.Rules['ZA0001'] -eq 2) "ZA0001 counted $($merged.Rules['ZA0001']), not 2: a result repeated by a second target framework counts once, and one outside the files counts not at all."
	Assert-Check ($merged.Rules['ZA0002'] -eq 0 -and $merged.Rules['ZA0101'] -eq 1 -and $merged.Rules['ZA0102'] -eq 1) 'A rule that ran and found nothing is not a zero entry, or a half of a pair is not counted by its own build.'
	Assert-Check ($merged.Outside -eq 2) "The findings outside the counted files are $($merged.Outside), not 2 (the one result outside the files, read in the logs of two target frameworks)."
	Assert-Check ($merged.Version -ceq '1.2.3') 'The analyzers version is not read from the version file of the build.'
	Assert-Check ($merged.Followed.Count -eq 1 -and $merged.Followed['ZA0001'] -eq 12) "The followed places of ZA0001 are $($merged.Followed['ZA0001']), not 5 + 7: a report from a file outside the solution counts too, or one file counts twice."

	# Each build asks the package for its survey report and turns the report's own rule on, so each names the files its analyzers read.
	# An ID line of the generated config outranks a bulk line of an .editorconfig.
	$reportPairs = @(Get-PairList)
	$reportPairIds = @($reportPairs | ForEach-Object { $_.First; $_.Second })
	$reportA = New-Object 'System.Collections.Generic.List[string]'
	$reportB = New-Object 'System.Collections.Generic.List[string]'

	foreach ($spec in @(@{ Name = 'A'; Singles = $true; List = $reportA }, @{ Name = 'B'; Singles = $false; List = $reportB })) {
		$specDirectory = Join-Path $work "build-file-$($spec.Name)"
		$null = New-Item -ItemType Directory -Path $specDirectory
		$specFiles = New-BuildFile -Directory $specDirectory -Build $spec.Name -Enabled @($reportPairs | ForEach-Object { if ($spec.Singles) { $_.First } else { $_.Second } }) -WithSingles $spec.Singles -PairIds $reportPairIds
		$spec.List.Add([System.IO.File]::ReadAllText($specFiles.Targets))
	}

	foreach ($spec in @(@{ Name = 'A'; Text = $reportA[0] }, @{ Name = 'B'; Text = $reportB[0] })) {
		Assert-Check ($spec.Text.Contains('stanza_survey = true') -and $spec.Text.Contains('dotnet_diagnostic.ZA1103.severity = suggestion')) "Build $($spec.Name) does not set stanza_survey or turn ZA1103 on in its generated config, so it names no file."
		Assert-Check (-not $spec.Text.Contains('stanza_declaration_shapes')) "Build $($spec.Name) sets a variant key, though it was given none."
	}

	# A build of a variant gets its key lines in the generated config, beside the rules of build A.
	$keyDirectory = Join-Path $work 'build-file-keys'
	$null = New-Item -ItemType Directory -Path $keyDirectory
	$keyFiles = New-BuildFile -Directory $keyDirectory -Build 'C' -Enabled @($reportPairs | ForEach-Object { $_.First }) -WithSingles $true -PairIds $reportPairIds -KeyLines @('stanza_declaration_shapes = merge', 'stanza_region_padding = tight')
	$keyText = [System.IO.File]::ReadAllText($keyFiles.Targets)

	Assert-Check ($keyText.Contains('<_StanzaSurveyLine Include="stanza_declaration_shapes = merge" />') -and $keyText.Contains('<_StanzaSurveyLine Include="stanza_region_padding = tight" />')) 'A build of a variant does not write its key lines into the generated config.'
	Assert-Check ($keyText.Contains('_StanzaSurveyOn Include="@(_StanzaSurveyKnown)" Exclude="@(_StanzaSurveyPair)"')) 'A build of a variant does not enable the single rules, so its values would be measured beside other rules than the default is.'

	# Build B, where the single rules are none, would count a gap that a rule of build A owns a second time, so its counts are dropped and its files kept.
	$countless = Get-SurveyState -Directory $directoryB -Name 'B' -Counts $false -Counted $counted

	Assert-Check ($countless.Followed.Count -eq 0 -and $countless.Receivers.Count -eq 0) 'A build read without its counts keeps a followed count or a receiver.'
	Assert-Check ($countless.Files.Count -eq 2 -and $countless.Files.SetEquals($counted)) "A build read without its counts names $($countless.Files.Count) files, not the 2 its report names."

	# A project where the report is off for some files, by its severity or by the key, gets a warning for each, because those files drop out of every count.
	$gapResults = @((New-LogResult 'ZA1103' 'stanza_survey off' $fileX 1), (New-LogResult 'ZA1103' 'stanza_survey off' $fileY 1))
	$gap = New-UnitBuild -Name 'gap' -Enabled @('ZA0001') -Known @('ZA0001', 'ZA1103') -Suppressed @('ZA1103') -Results $gapResults -Version $null
	$gapWarnings = (Get-ReportGapWarning @(Get-SurveyState -Directory $gap -Name 'A')) -join ' | '
	$expectedGap = @(
		'P (net8.0) turns off ZA1103, the survey report, in at least part of the code, so the survey leaves out the files there.'
		'P (net9.0) turns off ZA1103, the survey report, in at least part of the code, so the survey leaves out the files there.'
		'P (net8.0) turns off stanza_survey for 2 files, so the survey leaves them out.'
		'P (net9.0) turns off stanza_survey for 2 files, so the survey leaves them out.'
	) -join ' | '

	Assert-Check ($gapWarnings -ceq $expectedGap) "The warnings for a report that is off in part are '$gapWarnings', not '$expectedGap'."

	# The files the analyzers read come from the report, once each, whichever way the log spells an address and however many target frameworks repeat it.
	$rawA = Get-SurveyState -Directory $directoryA -Name 'A'
	$rawB = Get-SurveyState -Directory $directoryB -Name 'B' -Counts $false
	$read = Get-ReadFile -States @($rawA, $rawB) -Directory $unitDirectory

	Assert-Check ($read.Count -eq 2 -and $read.SetEquals($counted)) "The files read are $(@($read) -join ', '), not X.cs and Y.cs."

	# A file that one build compiles from its own intermediate directory lies outside the solution directory, so no build is compared on it.
	$stampResults = @((New-LogResult 'ZA1103' 'stanza_survey file' $fileX 1), (New-LogResult 'ZA1103' 'stanza_survey file' $fileY 1), (New-LogResult 'ZA1103' 'stanza_survey file' $outsideFile 1))
	$stamped = New-UnitBuild -Name 'stamped' -Enabled @('ZA0102') -Known @('ZA0102') -Results $stampResults -Version $null
	$stampError = $null

	try {
		$read = Get-ReadFile -States @($rawA, (Get-SurveyState -Directory $stamped -Name 'B' -Counts $false)) -Directory $unitDirectory
	}
	catch {
		$stampError = $_.Exception.Message
	}

	Assert-Check ($null -eq $stampError -and $read.Count -eq 2 -and $read.SetEquals($counted)) "A file one build names outside the solution directory changes the files read, or stops the run: $stampError"

	$fewer = New-UnitBuild -Name 'fewer' -Enabled @('ZA0102') -Known @('ZA0102') -Results @((New-LogResult 'ZA1103' 'stanza_survey file' $fileX 1)) -Version $null
	$disagreement = $null

	try {
		$null = Get-ReadFile -States @($rawA, (Get-SurveyState -Directory $fewer -Name 'B' -Counts $false)) -Directory $unitDirectory
	}
	catch {
		$disagreement = $_.Exception.Message
	}

	Assert-Check ($disagreement -match 'build A names 2 files and that of build B names 1, and they differ at .*Y\.cs') "Builds whose reports name other files do not stop the run with both counts and a file: $disagreement"

	# Only the files read that lie in the solution directory are measured, and a file on disk that no build read is not.
	$measured = Join-Path $work 'measured'
	Write-TestFile (Join-Path $measured 'In.cs') "namespace Fixture;`n`npublic class In`n{`n}`n"
	Write-TestFile (Join-Path $measured 'Unread.cs') "namespace Fixture;`n"
	Write-TestFile (Join-Path $work 'Beside.cs') "namespace Fixture;`n"
	$readFiles = New-Object 'System.Collections.Generic.HashSet[string]'
	$null = $readFiles.Add((ConvertTo-PathKey (Join-Path $measured 'In.cs')))
	$null = $readFiles.Add((ConvertTo-PathKey (Join-Path $work 'Beside.cs')))
	$measure = Measure-Source -Directory $measured -Files $readFiles

	Assert-Check ($measure.Files -eq 1 -and $measure.Lines -eq 5 -and $measure.Set.Contains((ConvertTo-PathKey (Join-Path $measured 'In.cs')))) "Measure-Source counted $($measure.Files) files and $($measure.Lines) lines, not In.cs alone with 5 lines."

	# A file the report names inside the solution directory that is not on disk stops the run, naming it, rather than counting nothing for it.
	$null = $readFiles.Add((ConvertTo-PathKey (Join-Path $measured 'Gone.cs')))
	$missingError = $null

	try {
		$null = Measure-Source -Directory $measured -Files $readFiles
	}
	catch {
		$missingError = $_.Exception.Message
	}

	Assert-Check ($missingError -match 'names .*Gone\.cs as read, but no such file exists') "A named file that is not on disk does not stop Measure-Source with its path: $missingError"

	# A path spelled with an 8.3 short name has the key of its long spelling. The check proves nothing on a volume that makes no short names.
	$longName = Join-Path $measured 'A Long Directory Name'
	Write-TestFile (Join-Path $longName 'Long.cs') "namespace Fixture;`n"

	if ($env:OS -eq 'Windows_NT') {
		$shortFile = (New-Object -ComObject Scripting.FileSystemObject).GetFile((Join-Path $longName 'Long.cs')).ShortPath

		Assert-Check ((ConvertTo-PathKey $shortFile) -ceq (ConvertTo-PathKey (Join-Path $longName 'Long.cs'))) "The short path $shortFile has the key $(ConvertTo-PathKey $shortFile), not that of its long spelling."
	}

	Assert-Check ($unitStates[0].Files.Count -eq 2 -and $unitStates[0].Files.Contains((ConvertTo-PathKey $fileY))) 'The error log lost a file under use~it.'

	$invalid = New-LogResult 'ZA1103' 'stanza_survey file' -RawUri 'file://[invalid'
	$badLog = New-UnitBuild -Name 'bad-path' -Enabled @('ZA0001') -Known @('ZA0001') -Results @((New-LogResult 'ZA1103' 'stanza_survey file' $fileX 1), $invalid)
	$message = ''

	try {
		$null = Get-SurveyState -Directory $badLog
	}
	catch {
		$message = $_.Exception.Message
	}

	Assert-Check ($message -match 'usable file URI') 'A file report with an invalid path silently lost a file.'

	$app = Join-Path $work 'app'
	Assert-Check ((Get-RepositoryPath $app (Join-Path $app 'Demo.slnx')) -ceq 'Demo.slnx') 'The check lost the name of a solution inside the repository.'

	foreach ($sibling in 'app-copy', 'else', 'APP') {
		$relative = $null

		try {
			$relative = Get-RepositoryPath $app (Join-Path $work "$sibling/Demo.slnx")
		}
		catch {
			if ($_.Exception.Message -notmatch 'outside the repository') {
				throw
			}
		}

		$inside = $sibling -ceq 'APP' -and $env:OS -eq 'Windows_NT'
		Assert-Check (($null -ne $relative) -eq $inside) "The check misjudged a path under $sibling beside app."
	}

	$linked = Join-Path $work 'linked'
	$sentinel = Join-Path $linked 'original.txt'
	$settings = Join-Path $linked '.editorconfig'
	$output = Join-Path $linked 'stanza-survey.json'
	$proposal = Join-Path $linked 'proposal.txt'
	Write-TestFile $sentinel 'root = true'
	Write-TestFile $proposal '[*.cs]'
	$null = New-Item -ItemType HardLink -Path $settings, $output -Target $sentinel

	if ($env:OS -ne 'Windows_NT' -and [System.Environment]::Version.Major -ge 7) {
		[System.IO.File]::SetUnixFileMode($sentinel, 'UserRead, UserWrite')
	}

	Add-ProposalFile $linked $proposal
	Write-SurveyFile $output '{}'

	Assert-Check ([System.IO.File]::ReadAllText($sentinel) -ceq "root = true`n") 'A survey write changed another name of its destination.'
	Assert-Check ([System.IO.File]::ReadAllText($settings) -ceq "root = true`n`n[*.cs]`n") 'The proposal did not keep the original settings.'
	Assert-Check ([System.IO.File]::ReadAllText($output) -ceq '{}') 'The survey did not replace its report.'

	if ($env:OS -ne 'Windows_NT' -and [System.Environment]::Version.Major -ge 7) {
		Assert-Check ([System.IO.File]::GetUnixFileMode($output) -eq [System.IO.File]::GetUnixFileMode($sentinel)) 'The survey changed the file permissions.'
	}

	$expectedReceivers = 'db 150,ctx 20,ctx.Set 20,d 4,c 3'
	Assert-Check ((($merged.Receivers | ForEach-Object { "$($_.Key) $($_.Value)" }) -join ',') -ceq $expectedReceivers) "The receivers are '$((($merged.Receivers | ForEach-Object { "$($_.Key) $($_.Value)" }) -join ','))', not '$expectedReceivers': five at most, most calls first, a file counted once whichever way its address is spelled, and none from a file outside the solution."

	$unitSource = [pscustomobject]@{ Files = 2; Lines = 30; Counts = @(1..20 | ForEach-Object { 0 }); Over = 3; Set = $counted }
	$json = ConvertTo-SurveyJson -Merged $merged -Source $unitSource
	$parsed = $json | ConvertFrom-Json

	Assert-Check ($parsed.format -eq 2 -and $parsed.product -ceq 'csharp' -and $parsed.generator -ceq 'survey.ps1' -and $parsed.analyzersVersion -ceq '1.2.3') 'The header of the file is not the contract.'
	Assert-Check ($null -ne $parsed.PSObject.Properties['variants'] -and @($parsed.variants.PSObject.Properties).Count -eq 0) 'A survey that measured no setting does not hold an empty variants object.'
	Assert-Check ($parsed.rules.ZA0001.followed -eq 12 -and $parsed.rules.ZA0001.findings -eq 2) 'ZA0001 does not hold findings 2 and followed 12.'
	Assert-Check ($null -eq $parsed.rules.ZA0002.PSObject.Properties['followed']) 'A rule whose followed places were not counted holds a followed key.'
	Assert-Check (@($parsed.receivers).Count -eq 5 -and $parsed.receivers[0].name -ceq 'db' -and $parsed.receivers[0].calls -eq 150) 'The receivers of the file are not the five most called.'
	Assert-Check ($parsed.lineLengths.bucket -eq 10 -and $parsed.lineLengths.counts.Count -eq 20 -and $parsed.lineLengths.over -eq 3) 'The line lengths of the file are not the contract.'

	# A case-sensitive file system can hold X.cs and x.cs. Each target compiles both.
	& {
		$caseInsensitivePaths = $false
		$otherX = Join-Path $unitDirectory 'src/x.cs'
		$paths = New-Object 'System.Collections.Generic.HashSet[string]'
		$null = $paths.Add((ConvertTo-PathKey $fileX))
		$null = $paths.Add((ConvertTo-PathKey $otherX))

		$caseResults = @(
			(New-LogResult '' 'stanza_survey followed ZA0001 5' $fileX 1)
			(New-LogResult '' 'stanza_survey followed ZA0001 7' $otherX 1)
			(New-LogResult '' 'stanza_survey receiver db 2' $fileX 1)
			(New-LogResult '' 'stanza_survey receiver Db 1' $fileX 1)
			(New-LogResult '' 'stanza_survey receiver DB 1' $fileX 1)
			(New-LogResult '' 'stanza_survey receiver db 3' $otherX 1)
		)

		$caseDirectory = New-UnitBuild -Name 'case' -Enabled @('ZA0001') -Known @('ZA0001') -Results $caseResults
		$caseState = Get-SurveyState -Directory $caseDirectory -Counted $paths
		$caseMerged = Merge-SurveyState @($caseState, $caseState)
		$caseJson = ConvertTo-SurveyJson -Merged $caseMerged -Source $unitSource

		Assert-Check ($caseMerged.Followed['ZA0001'] -eq 12) 'The followed places of X.cs and x.cs must add up once each.'
		$expected = '"receivers": [{ "name": "db", "calls": 5 }, { "name": "DB", "calls": 1 }, { "name": "Db", "calls": 1 }]'
		Assert-Check ($caseJson.Contains($expected)) "Receiver names must stay distinct and break ties in ordinal order. Expected $expected."
	}

	# Without the survey report of the analyzers, the file holds no followed key and no receiver.
	$plainA = New-UnitBuild -Name 'plain' -Enabled @('ZA0001') -Known @('ZA0001') -Results @((New-LogResult 'ZA0001' 'one' $fileX 3)) -Version $null
	$plain = (ConvertTo-SurveyJson -Merged (Merge-SurveyState @((Get-SurveyState -Directory $plainA -Counted $counted))) -Source $unitSource) | ConvertFrom-Json

	Assert-Check (@($plain.receivers).Count -eq 0 -and $null -eq $plain.rules.ZA0001.PSObject.Properties['followed'] -and $plain.analyzersVersion -ceq 'unknown') 'A survey without the analyzers report holds followed counts or receivers.'

	# The compiler's answer, read from the logs, says which rules are off. A rule off for a whole compilation, and a rule the compiler
	# suppressed for part of the code, are left out with their partners, and a rule with no partner alone. A rule of a build that did not
	# enable it is off there because the level is none, which says nothing.
	$unitPairs = Get-PairList

	$known = @('ZA0001', 'ZA0002', 'ZA0101', 'ZA0102', 'ZA0111', 'ZA0112', 'ZA0121')
	$directoryC = New-UnitBuild -Name 'c' -Enabled @('ZA0001', 'ZA0002', 'ZA0101', 'ZA0111', 'ZA0121') -Known $known -Results @() -Version $null -Disabled @('ZA0002', 'ZA0112', 'ZA0102') -Suppressed @('ZA0101') -SuppressedInSource @('ZA0121')
	$directoryD = New-UnitBuild -Name 'd' -Enabled @('ZA0102', 'ZA0112') -Known $known -Results @() -Version $null -Disabled @('ZA0112', 'ZA0111', 'ZA0101')
	$off = Merge-SurveyState -States @((Get-SurveyState -Directory $directoryC -Counted $counted), (Get-SurveyState -Directory $directoryD -Counted $counted)) -Pairs $unitPairs
	$leftOutIds = ($off.Excluded.Keys | Sort-Object) -join ','

	Assert-Check ($leftOutIds -ceq 'ZA0002,ZA0101,ZA0102,ZA0111,ZA0112') "The rules left out are $leftOutIds, not ZA0002 (off), ZA0101 (suppressed in part) and ZA0112 (off), with ZA0102 and ZA0111 for their partners."
	Assert-Check ((($off.Rules.Keys | Sort-Object) -join ',') -ceq 'ZA0001,ZA0121') "The rules of the file are $(($off.Rules.Keys | Sort-Object) -join ','), not ZA0001 and ZA0121: a rule suppressed in the source only (a #pragma or a SuppressMessage) stays in."

	if ($off.Excluded.ContainsKey('ZA0002') -and $off.Excluded.ContainsKey('ZA0101') -and $off.Excluded.ContainsKey('ZA0102') -and $off.Excluded.ContainsKey('ZA0111')) {
		Assert-Check ($off.Excluded['ZA0002'].Where -ceq 'in at least part of the code' -and $off.Excluded['ZA0002'].Because -ceq 'ZA0002' -and (@($off.Excluded['ZA0002'].Projects) -join ',') -ceq 'P (net8.0),P (net9.0)') "ZA0002 does not say that project P turns it off in at least part of the code: $($off.Excluded['ZA0002'] | ConvertTo-Json -Compress)"
		Assert-Check ($off.Excluded['ZA0101'].Where -ceq 'in at least part of the code' -and $off.Excluded['ZA0102'].Because -ceq 'ZA0101') 'ZA0101 does not say it is off in at least part of the code, or ZA0102 does not say it is left out for ZA0101.'
		Assert-Check ($off.Excluded['ZA0111'].Because -ceq 'ZA0112' -and $off.Excluded['ZA0111'].Where -ceq 'in at least part of the code') 'ZA0111 does not say it is left out for ZA0112, which is off in at least part of the code.'
	}

	# -----------------------------------------------------------------------------------------------------------------
	# The settings that pick a variant
	# -----------------------------------------------------------------------------------------------------------------

	# The table is checked against the option pages: the default comes first, the values and the rules are the ones the page lists, and no rule is half of a pair.
	$variantList = @(Get-VariantList)
	$tableRows = @($variantTable -split "`r?`n" | Where-Object { $_.Trim() })
	$pairHalves = @($unitPairs | ForEach-Object { $_.First; $_.Second })

	Assert-Check ($variantList.Count -eq $tableRows.Count -and $variantList.Count -gt 0) "A row of the variant table is not a key, its values and its rules: $($tableRows.Count) rows, $($variantList.Count) read."
	Assert-Check (@($variantList | Select-Object -ExpandProperty Key -Unique).Count -eq $variantList.Count) 'A key is in the variant table twice.'

	foreach ($variant in $variantList) {
		$page = Join-Path $root "docs/csharp/options/$($variant.Key).md"

		if (-not (Test-Path -LiteralPath $page)) {
			Assert-Check $false "$($variant.Key) of the variant table has no option page."

			continue
		}

		$pageText = [System.IO.File]::ReadAllText($page)
		$pageDefault = [regex]::Match($pageText, '(?m)^Default: `([a-z_-]+)`\.').Groups[1].Value
		$pageValues = @([regex]::Matches($pageText, '(?m)^\|\s*`([a-z_-]+)`\s*\|') | ForEach-Object { $_.Groups[1].Value })
		$pageRules = @([regex]::Matches(([regex]::Match(($pageText -replace "`r", ''), '(?ms)^Read by .*?(?:\n\n|\z)').Value), 'ZA\d{4}') | ForEach-Object { $_.Value } | Sort-Object -Unique)

		Assert-Check ($variant.Values[0] -ceq $pageDefault) "$($variant.Key) starts with $($variant.Values[0]) in the table, but its page says the default is $pageDefault."
		Assert-Check ((($variant.Values | Sort-Object) -join ',') -ceq (($pageValues | Sort-Object) -join ',')) "$($variant.Key) takes $($variant.Values -join ',') in the table, but its page lists $($pageValues -join ',')."
		Assert-Check ((($variant.Rules | Sort-Object) -join ',') -ceq ($pageRules -join ',')) "$($variant.Key) changes $($variant.Rules -join ',') in the table, but its page says it is read by $($pageRules -join ',')."
		Assert-Check (@($variant.Rules | Where-Object { $levelIds -notcontains $_ }).Count -eq 0) "$($variant.Key) names a rule in the table that no level holds."
		Assert-Check (@($variant.Rules | Where-Object { $pairHalves -contains $_ }).Count -eq 0) "$($variant.Key) names a half of a pair in the table, which the builds of its values would count twice."
	}

	# Keys that share no rule can share a build unless one must run alone.
	$schedule = @(
		[pscustomobject]@{ Key = 'k1'; Alone = $false; Values = @('a', 'b', 'c'); Rules = @('R1', 'R2') }
		[pscustomobject]@{ Key = 'k2'; Alone = $false; Values = @('x', 'y'); Rules = @('R3') }
		[pscustomobject]@{ Key = 'k3'; Alone = $false; Values = @('p', 'q'); Rules = @('R2', 'R4') }
	)

	$scheduled = @(Get-VariantBuild $schedule)
	$placed = @($scheduled | ForEach-Object { $_.Positions.Keys | ForEach-Object { "$_" } }).Count

	Assert-Check ($scheduled.Count -eq 3 -and $placed -eq 4) "The schedule holds $($scheduled.Count) builds with $placed values, not 3 builds with the 4 non-default values."
	Assert-Check ($scheduled.Count -eq 3 -and $scheduled[0].Positions['k1'] -eq 1 -and $scheduled[0].Positions['k2'] -eq 1 -and -not $scheduled[0].Positions.Contains('k3')) 'The first build does not hold the first value of k1 beside the first value of k2, which share no rule.'
	Assert-Check ($scheduled.Count -eq 3 -and $scheduled[1].Positions['k1'] -eq 2 -and $scheduled[2].Positions['k3'] -eq 1) 'The second value of k1 and the value of k3, which share a rule with it, do not take builds of their own.'

	$realSchedule = @(Get-VariantBuild $variantList)
	$longest = ($variantList | ForEach-Object { $_.Values.Count } | Measure-Object -Maximum).Maximum

	Assert-Check ($realSchedule.Count -ge $longest - 1) "The real table takes $($realSchedule.Count) builds, fewer than the longest list of values needs."

	foreach ($build in $realSchedule) {
		$seen = New-Object 'System.Collections.Generic.HashSet[string]'

		foreach ($key in $build.Positions.Keys) {
			$setting = @($variantList | Where-Object { $_.Key -ceq $key })[0]
			Assert-Check (-not $setting.Alone -or $build.Positions.Count -eq 1) "$key must run alone but shares a build with $($build.Positions.Keys -join ', ')."

			foreach ($rule in $setting.Rules) {
				Assert-Check ($seen.Add($rule)) "A build of the real table varies two keys that change $rule."
			}
		}
	}

	# The places where the values of a key disagree, counted from the builds of its values: a finding every value leaves is no one value's.
	# Here a is the default, with 3 findings of ZA0301 and ZA0302 of which one is shared by all, b has the same ZA0301 place and another ZA0302 place, and c has the shared one only.
	$keyTable = @([pscustomobject]@{ Key = 'stanza_k'; Values = @('a', 'b', 'c'); Rules = @('ZA0301', 'ZA0302') })
	$trackedRules = New-Object 'System.Collections.Generic.HashSet[string]'
	$null = $trackedRules.UnionWith([string[]] @('ZA0301', 'ZA0302'))
	$shared = New-LogResult 'ZA0301' 'shared' $fileX 3

	# ZA0301 reports followed places in a and b, and none in c, which counts zero. ZA0302 never reports them, so its followed count is absent.
	$valueA = New-UnitBuild -Name 'va' -Enabled @('ZA0301', 'ZA0302') -Known @('ZA0301', 'ZA0302') -Results @($shared, (New-LogResult 'ZA0301' 'asks' $fileX 5), (New-LogResult 'ZA0302' 'asks' $fileY 7), (New-LogResult 'ZA0302' 'outside' $outsideFile 7), (New-LogResult '' 'stanza_survey followed ZA0301 2' $fileX 1)) -Version $null
	$valueB = New-UnitBuild -Name 'vb' -Enabled @('ZA0301', 'ZA0302') -Known @('ZA0301', 'ZA0302') -Results @($shared, (New-LogResult 'ZA0301' 'asks' $fileX 5), (New-LogResult 'ZA0302' 'asks' $fileY 9), (New-LogResult '' 'stanza_survey followed ZA0301 5' $fileX 1), (New-LogResult '' 'stanza_survey followed ZA0301 3' $fileY 1)) -Version $null
	$valueC = New-UnitBuild -Name 'vc' -Enabled @('ZA0301', 'ZA0302') -Known @('ZA0301', 'ZA0302') -Results @($shared) -Version $null
	$valueStates = @(foreach ($directory in @($valueA, $valueB, $valueC)) { Get-SurveyState -Directory $directory -Counted $counted -Tracked $trackedRules })
	$variantMerged = Merge-SurveyState -States @($valueStates[0]) -Variants $keyTable -VariantStates @{ stanza_k = $valueStates }
	$counts = @($variantMerged.Variants[0].Values | ForEach-Object { "$($_.Value)=$($_.Findings)" }) -join ','

	Assert-Check (@($variantMerged.Variants).Count -eq 1 -and $variantMerged.Variants[0].Places -eq 3) "The key has $($variantMerged.Variants[0].Places) places, not the 3 where its values differ (2 of a and 2 of b, with one shared)."
	Assert-Check ($counts -ceq 'a=2,b=2,c=0') "The findings of the values are $counts, not a=2,b=2,c=0: the finding all three share, the one outside the counted files and the one of another build do not count."

	# The shared finding is no value's, so a key whose values leave the same findings has no place at all.
	$sameStates = @(foreach ($directory in @($valueC, $valueC)) { Get-SurveyState -Directory $directory -Counted $counted -Tracked $trackedRules })
	$sameMerged = Merge-SurveyState -States @($sameStates[0]) -Variants @([pscustomobject]@{ Key = 'stanza_k'; Values = @('a', 'b'); Rules = @('ZA0301', 'ZA0302') }) -VariantStates @{ stanza_k = $sameStates }

	Assert-Check ($sameMerged.Variants[0].Places -eq 0 -and $sameMerged.Variants[0].Values[0].Findings -eq 0 -and $sameMerged.Variants[0].Values[1].Findings -eq 0) 'A key whose values leave the same findings counts places or findings.'

	# A key with a rule that is off in part of the code is left out, because that rule reports nothing whatever the code does.
	$offKey = New-UnitBuild -Name 'voff' -Enabled @('ZA0301', 'ZA0302') -Known @('ZA0301', 'ZA0302') -Results @($shared) -Version $null -Disabled @('ZA0302')
	$offStates = @(foreach ($directory in @($offKey, $valueB)) { Get-SurveyState -Directory $directory -Counted $counted -Tracked $trackedRules })
	$offMerged = Merge-SurveyState -States @($offStates[0]) -Variants $keyTable -VariantStates @{ stanza_k = @($offStates[0], $offStates[1], $offStates[1]) }

	Assert-Check (@($offMerged.Variants).Count -eq 0 -and @($offMerged.LeftOut).Count -eq 1 -and $offMerged.LeftOut[0].Key -ceq 'stanza_k' -and $offMerged.LeftOut[0].Rule -ceq 'ZA0302') 'A key with a rule that is off is not left out, or does not name the rule.'

	$variantSource = [pscustomobject]@{ Files = 2; Lines = 30; Counts = @(1..20 | ForEach-Object { 0 }); Over = 3; Set = $counted }
	$variantJson = (ConvertTo-SurveyJson -Merged $variantMerged -Source $variantSource) | ConvertFrom-Json

	Assert-Check ($variantJson.format -eq 2 -and $variantJson.variants.stanza_k.places -eq 3) 'The file does not hold the places of the key.'
	Assert-Check ((@($variantJson.variants.stanza_k.values.PSObject.Properties | ForEach-Object { "$($_.Name)=$($_.Value.findings)" }) -join ',') -ceq 'a=2,b=2,c=0') 'The file does not hold the findings of each value, in the order of the table.'

	# Each value holds the findings and the followed places of the rules of its key, counted in the build of that value.
	$valueRules = $variantJson.variants.stanza_k.values
	$ruleCounts = { param($value, $rule) $entry = $valueRules.$value.rules.$rule; "$($entry.findings)/$(if ($null -eq $entry.PSObject.Properties['followed']) { '-' } else { $entry.followed })" }
	$ruleText = @(foreach ($value in 'a', 'b', 'c') { foreach ($rule in 'ZA0301', 'ZA0302') { "$value.$rule=$(& $ruleCounts $value $rule)" } }) -join ','

	Assert-Check ($ruleText -ceq 'a.ZA0301=2/2,a.ZA0302=1/-,b.ZA0301=2/8,b.ZA0302=1/-,c.ZA0301=1/0,c.ZA0302=0/-') "The file holds the counts of the rules of each value as $ruleText, not the findings and the followed places of its build, with zero for a rule that reports them in no place of one value."

	# A name that needs escaping stays valid JSON.
	$odd = [pscustomobject]@{ Rules = @{ ZA0001 = 1 }; Followed = @{}; Receivers = @([pscustomobject]@{ Key = 'a"b\c'; Value = 2 }); Version = $null; Outside = 0; Variants = @() }
	$oddJson = (ConvertTo-SurveyJson -Merged $odd -Source $unitSource) | ConvertFrom-Json

	Assert-Check ($oddJson.receivers[0].name -ceq 'a"b\c') 'A receiver name with a quote and a backslash does not survive the file.'

	# Only the SDK failure writing a default severity to SARIF calls for configuration advice.
	& {
		$LASTEXITCODE = 1
		function dotnet { $buildOutput }

		$severity = "error : Unexpected value 'Default' of type 'Microsoft.CodeAnalysis.ReportDiagnostic'"
		$logger = 'error : at Microsoft.CodeAnalysis.SarifV2ErrorLogger.WriteInvocations'
		foreach ($buildOutput in @(@($severity, $logger), @($severity), @($logger), @('error CS1002'))) {
			$message = ''

			try {
				Invoke-SurveyBuild -SolutionPath 'Probe.csproj' -Name 'B' -Files @{ Props = ''; Targets = '' }
			}
			catch {
				$message = $_.Exception.Message
			}

			Assert-Check ($message.Contains('Build B') -and $message.Contains($buildOutput[0])) 'A survey build failure lost the build name or compiler error.'
			Assert-Check ($message.Contains('.severity = default') -eq ($buildOutput.Count -eq 2)) "Wrong SARIF guidance for $buildOutput."
		}
	}

	# A directory can disappear after discovery. Entry must fail even with the script's normal error preference.
	& {
		$ErrorActionPreference = 'Continue'
		$before = (Get-Location).Path
		$depth = @(Get-Location -Stack).Count
		$targets = $env:CustomAfterDirectoryBuildTargets
		$reuse = $env:MSBUILDDISABLENODEREUSE
		$calls = New-Object System.Collections.Generic.List[string]
		function Invoke-Recorder { $calls.Add((Get-Location).Path) }

		$message = ''
		try {
			Invoke-FormatRun -Directory (Join-Path $work 'missing') -Command 'Invoke-Recorder' -TargetsFile 'missing.targets' 2>$null
		}
		catch {
			$message = $_.Exception.Message
		}

		Assert-Check ($message -and $calls.Count -eq 0) 'The formatter ran after entry to its directory failed.'
		Assert-Check ((Get-Location).Path -eq $before -and @(Get-Location -Stack).Count -eq $depth) 'Failed entry changed the location stack.'
		Assert-Check ($targets -ceq $env:CustomAfterDirectoryBuildTargets -and $reuse -ceq $env:MSBUILDDISABLENODEREUSE) 'Failed entry changed the build environment.'
	}

	if ($UnitOnly) {
		Complete-Checks

		return
	}

	# -----------------------------------------------------------------------------------------------------------------
	# The package the fixtures restore
	# -----------------------------------------------------------------------------------------------------------------

	if ($Package) {
		$feed = (Resolve-Path -LiteralPath $Package).Path
	}
	else {
		$feed = Join-Path $work 'feed'
		$null = New-Item -ItemType Directory -Path $feed

		# A version no earlier run packed, so the NuGet cache cannot hand a fixture a stale package.
		$version = '0.0.0-survey' + [guid]::NewGuid().ToString('N').Substring(0, 8)

		Push-Location (Join-Path $root 'dotnet')

		try {
			& dotnet pack 'src/Nickelony.Stanza.Analyzers.Package' -c Release -o $feed --nologo -v q "-p:Version=$version" | Out-Host
		}
		finally {
			Pop-Location
		}

		if ($LASTEXITCODE -ne 0) {
			throw 'Packing the analyzers failed.'
		}
	}

	$packageFile = Get-ChildItem -LiteralPath $feed -Filter 'Nickelony.Stanza.Analyzers.*.nupkg' | Select-Object -First 1

	if ($null -eq $packageFile) {
		throw "No Nickelony.Stanza.Analyzers package is in $feed."
	}

	$version = $packageFile.Name -replace '^Nickelony\.Stanza\.Analyzers\.(.+)\.nupkg$', '$1'
	$globalPackages = (@(dotnet nuget locals global-packages --list)[-1] -replace '^global-packages:\s*', '').Trim()
	$cachedPackage = Join-Path (Join-Path $globalPackages 'nickelony.stanza.analyzers') $version.ToLowerInvariant()

	if (Test-Path -LiteralPath $cachedPackage) {
		Remove-Item -LiteralPath $cachedPackage -Recurse -Force
	}

	# Writes the files of the fixture solution, and the settings it shares with the repository fixture.
	function New-Fixture {
		param([string] $Directory)

		$feedUri = $feed.Replace('\', '/')

		Write-TestFile (Join-Path $Directory 'NuGet.Config') @"
<?xml version="1.0" encoding="utf-8"?>
<configuration>
	<packageSources>
		<clear />
		<add key="local" value="$feedUri" />
	</packageSources>
</configuration>
"@

		Write-TestFile (Join-Path $Directory 'Probe.csproj') @"
<Project Sdk="Microsoft.NET.Sdk">
	<PropertyGroup>
		<TargetFramework>net8.0</TargetFramework>
		<Nullable>enable</Nullable>
	</PropertyGroup>
	<ItemGroup>
		<PackageReference Include="Nickelony.Stanza.Analyzers" Version="$version" PrivateAssets="all" />
	</ItemGroup>
</Project>
"@

		Write-TestFile (Join-Path $Directory 'Probe.slnx') @'
<Solution>
	<Project Path="Probe.csproj" />
</Solution>
'@

		Write-TestFile (Join-Path $Directory '.editorconfig') @'
root = true

[*.cs]
indent_style = tab
indent_size = 4
'@

		# A.cs holds one place for each half of the accessor pair, the null-check pair and the trailing-comma pair,
		# where the code of its first property follows the first half and the code of its second follows the second.
		Write-TestFile (Join-Path $Directory 'A.cs') @'
namespace Fixture;

public class A
{
	private static readonly int[] Without =
	{
		1,
		2
	};

	private static readonly int[] With =
	{
		1,
		2,
	};

	private int _a;
	private int _b;

	public int First
	{
		get
		{
			return _a;
		}

		set
		{
			_a = value;
		}
	}

	public int Second
	{
		get
		{
			return _b;
		}
		set
		{
			_b = value;
		}
	}

	public bool IsEmptyOld(string? text)
	{
		int length = 0;

		if (text == null)
		{
			return true;
		}

		return length == 0;
	}

	public bool IsEmptyNew(string? text)
	{
		int length = 0;

		if (text is null)
		{
			return true;
		}

		return length == 0;
	}
}
'@

		# B.cs holds lines of known length: a tab counts as 4 columns here.
		$wide = 'x' * 190
		$medium = 'x' * 100

		Write-TestFile (Join-Path $Directory 'B.cs') @"
namespace Fixture;

public static class B
{
	public const string Wide = "$wide";
	public const string Medium = "$medium";
`t`t`tpublic const string Deep = "";
}
"@

		# None of these counts: a file the generator names, a file whose header says it is generated, and a file below bin.
		$generated = @'
namespace Fixture;

public static class Generated
{
	public static bool Check(string? text) => text == null;
}
'@

		Write-TestFile (Join-Path $Directory 'C.g.cs') $generated
		Write-TestFile (Join-Path $Directory 'D.cs') ("// <auto-generated>`n// by a tool`n// </auto-generated>`n" + $generated.Replace('Generated', 'D'))
		Write-TestFile (Join-Path $Directory 'bin/Skipped.cs') $generated.Replace('Generated', 'Skipped')
	}

	# -----------------------------------------------------------------------------------------------------------------
	# A survey of the fixture solution
	# -----------------------------------------------------------------------------------------------------------------

	# A project can redirect a directory or an individual file after importing the survey props, even in only one inner build.
	$multi = Join-Path $work 'multi'
	New-Fixture $multi
	$project = Join-Path $multi 'Probe.csproj'
	$multiProject = [System.IO.File]::ReadAllText($project).Replace('<TargetFramework>net8.0</TargetFramework>', '<TargetFrameworks>net8.0;net10.0</TargetFrameworks>')
	$multiProject = $multiProject.Replace('</PropertyGroup>', '<GenerateDocumentationFile>true</GenerateDocumentationFile></PropertyGroup>')
	Write-TestFile $project $multiProject
	Assert-NoChainedTargets $project

	$multiBuild = Join-Path $work 'multi-build'
	$multiFiles = New-BuildFile -Directory $multiBuild -Build 'A' -Enabled @('ZA0101') -WithSingles $true -PairIds @('ZA0101', 'ZA0102')
	Assert-NoChainedTargets $project -BuildProperties (Get-SurveyBuildProperty $multiFiles.Props)
	Invoke-SurveyBuild -SolutionPath $project -Name 'A' -Files $multiFiles
	Assert-Check (@(Get-ChildItem -LiteralPath (Join-Path $multiBuild 'sarif') -Filter '*.sarif').Count -eq 2) 'The survey missed a target framework.'

	$outputs = @{
		OutputPath = 'custom/'
		IntermediateOutputPath = 'custom/'
		DocumentationFile = 'bin/Debug/net10.0/docs.xml'
		PdbFile = 'bin/Debug/net10.0/custom.pdb'
		ProjectRuntimeConfigDevFilePath = 'Probe.dev.json'
	}

	foreach ($property in $outputs.Keys) {
		$path = $outputs[$property]
		$custom = '<' + $property + ' Condition="''$(TargetFramework)'' == ''net10.0''">' + $path + '</' + $property + '>'

		if ($property -eq 'ProjectRuntimeConfigDevFilePath') {
			$custom += '<GenerateRuntimeConfigurationFiles>true</GenerateRuntimeConfigurationFiles>'
			$custom += '<GenerateRuntimeConfigDevFile>true</GenerateRuntimeConfigDevFile>'
		}

		Write-TestFile $project $multiProject.Replace('</PropertyGroup>', "$custom</PropertyGroup>")
		$existing = Join-Path $multi $(if ($path.EndsWith('/')) { 'custom/net10.0/Probe.dll' } else { $path })
		Write-TestFile $existing 'existing output'
		$message = ''

		try {
			Invoke-SurveyBuild -SolutionPath $project -Name 'A' -Files $multiFiles
		}
		catch {
			$message = $_.Exception.Message
		}

		Assert-Check ($message.Contains('outside the survey directory')) "The survey missed a custom $property. $message"
		Assert-Check ([System.IO.File]::ReadAllText($existing) -ceq "existing output`n") "The survey overwrote a file at a custom $property."
	}

	# Automatic packing can read the wrong output directory or overwrite an existing package.
	foreach ($framework in 'TargetFramework', 'TargetFrameworks') {
		$library = Join-Path $work $framework
		New-Fixture $library
		$libraryProject = Join-Path $library 'Probe.csproj'
		$pack = "<$framework>net10.0</$framework><GeneratePackageOnBuild>true</GeneratePackageOnBuild><PackageOutputPath>bin/</PackageOutputPath>"
		Write-TestFile $libraryProject ([System.IO.File]::ReadAllText($libraryProject).Replace('<TargetFramework>net8.0</TargetFramework>', $pack))
		$existing = Join-Path $library 'bin/Probe.1.0.0.nupkg'
		Write-TestFile $existing 'existing package'

		$build = Join-Path $work "$framework-build"
		$files = New-BuildFile -Directory $build -Build 'A' -Enabled @('ZA0101') -WithSingles $true -PairIds @('ZA0101', 'ZA0102')
		Invoke-SurveyBuild -SolutionPath $libraryProject -Name 'A' -Files $files
		Assert-Check (@(Get-ChildItem -LiteralPath (Join-Path $build 'sarif') -Filter '*.sarif').Count -eq 1) "Missing survey log for $framework."
		Assert-Check ([System.IO.File]::ReadAllText($existing) -ceq "existing package`n") "The survey replaced a package for $framework."
		Assert-Check (@(Get-ChildItem -LiteralPath $library, $build -Recurse -Filter '*.nupkg').Count -eq 1) "The survey made a package for $framework."

		# TreatAsLocalProperty lets a project override the command line, even in the outer build that packs.
		$local = [System.IO.File]::ReadAllText($libraryProject).Replace('<Project ', '<Project TreatAsLocalProperty="GeneratePackageOnBuild" ')
		Write-TestFile $libraryProject $local
		$blocked = Join-Path $work "$framework-blocked"
		$files = New-BuildFile -Directory $blocked -Build 'A' -Enabled @('ZA0101') -WithSingles $true -PairIds @('ZA0101', 'ZA0102')
		$message = ''

		try {
			Invoke-SurveyBuild -SolutionPath $libraryProject -Name 'A' -Files $files
		}
		catch {
			$message = $_.Exception.Message
		}

		Assert-Check ($message.Contains('GeneratePackageOnBuild')) "The survey missed local packing for $framework. $message"
		Assert-Check ([System.IO.File]::ReadAllText($existing) -ceq "existing package`n") "Local packing replaced the package for $framework."
		Assert-Check (@(Get-ChildItem -LiteralPath (Join-Path $blocked 'sarif') -Filter '*.sarif').Count -eq 0) "The survey compiled before refusing local packing for $framework."
	}

	$chain = '<CustomAfterDirectoryBuildTargets Condition="''$(TargetFramework)'' == ''net10.0''">$(MSBuildThisFileDirectory)own.targets</CustomAfterDirectoryBuildTargets>'
	$chainedProject = $multiProject.Replace('</PropertyGroup>', "$chain</PropertyGroup>")
	Write-TestFile (Join-Path $multi 'own.targets') '<Project />'
	$surveyChain = $chainedProject.Replace("'net10.0'", "'net10.0' and '`$(RunAnalyzers)' == 'true'")
	Write-TestFile $project $surveyChain
	Assert-NoChainedTargets $project
	$run = Invoke-SurveyScript -Arguments @('-Solution', 'Probe.slnx') -WorkingDirectory $multi
	Assert-Check ($run.ExitCode -ne 0 -and $run.Output -match 'Probe\.csproj sets CustomAfterDirectoryBuildTargets') "The survey missed a target framework condition.`n$($run.Output)"

	$fixture = Join-Path $work 'fixture'
	New-Fixture $fixture

	# E.cs names GeneratedCode, so it counts in no way: its finding and its lines stay out of the file.
	# The finding (a ZA0651 place) sits in a class without the attribute, because the compiler already hides a finding inside the attributed one.
	Write-TestFile (Join-Path $fixture 'E.cs') @'
namespace Fixture;

[System.CodeDom.Compiler.GeneratedCode("tool", "1.0")]
public static class E
{
}

public static class F
{
	public static bool Check(string? text) => text == null;
}
'@

	# Marked.cs is generated by a line of the .editorconfig, and Notes/Unbuilt.cs is a file no project compiles, so the analyzers read neither.
	$unread = "namespace Fixture;`n`npublic static class {0}`n{{`n`tpublic static bool Check(string? text) => text == null;`n}}`n"
	Write-TestFile (Join-Path $fixture 'Marked.cs') ($unread -f 'Marked')
	Write-TestFile (Join-Path $fixture 'Notes/Unbuilt.cs') ($unread -f 'Unbuilt')
	Add-Content -LiteralPath (Join-Path $fixture '.editorconfig') -Value "`n[Marked.cs]`ngenerated_code = true"
	$fixtureProject = Join-Path $fixture 'Probe.csproj'
	[System.IO.File]::WriteAllText($fixtureProject, ([System.IO.File]::ReadAllText($fixtureProject) -replace '</Project>', "`t<ItemGroup>`n`t`t<Compile Remove=`"Notes/**`" />`n`t</ItemGroup>`n</Project>"))

	$before = Get-FileSnapshot $fixture
	$run = Invoke-SurveyScript -Arguments @('-Solution', 'Probe.slnx') -WorkingDirectory $fixture

	Assert-Check ($run.ExitCode -eq 0) "The survey of the fixture exited with $($run.ExitCode).`n$($run.Output)"
	Assert-Check ($run.Output -match 'findings lie in files that the survey report ZA1103 does not name as read') "The survey does not say that the finding of E.cs, which the report does not name, is left out.`n$($run.Output)"

	$outputPath = Join-Path $fixture 'stanza-survey.json'
	$report = $null

	if (Test-Path -LiteralPath $outputPath) {
		$text = [System.IO.File]::ReadAllText($outputPath)
		$report = $text | ConvertFrom-Json

		Assert-Check ($text.EndsWith("}`n") -and -not $text.Contains("`r")) 'stanza-survey.json does not end with one line feed, or holds a carriage return.'
	}
	else {
		Assert-Check $false "The survey wrote no stanza-survey.json.`n$($run.Output)"
	}

	if ($null -ne $report) {
		Assert-Check ($report.format -eq 2 -and $report.product -ceq 'csharp' -and $report.generator -ceq 'survey.ps1') 'The header of the survey file is not the contract.'
		Assert-Check ($report.analyzersVersion -ceq $version) "analyzersVersion is '$($report.analyzersVersion)', not the package's $version."

		# A.cs holds 68 lines and B.cs holds 8. The analyzers read none of C.g.cs, D.cs, E.cs, Marked.cs, Notes/Unbuilt.cs and bin/Skipped.cs, so none counts.
		Assert-Check ($report.files -eq 2) "The survey counted $($report.files) files, not 2: a file the generator names, a file with the generated header, a file that names GeneratedCode, a file the .editorconfig marks generated and files no project compiles stay out."
		Assert-Check ($report.lines -eq 76) "The survey counted $($report.lines) lines, not 76."

		# By hand, with a tab counting as 4 columns: B.cs holds one line of 224 columns, which is over the 200 the buckets reach,
		# one of 136 columns (bucket 13) and one of 42 columns (bucket 4, which holds five lines in all).
		# The other 73 lines of A.cs and B.cs are shorter than 40 columns, and fall in the first four buckets.
		$expectedCounts = @(42, 12, 15, 0, 5, 0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0)
		Assert-Check (($report.lineLengths.counts -join ',') -ceq ($expectedCounts -join ',')) "The line-length counts are $($report.lineLengths.counts -join ','), not $($expectedCounts -join ',')."
		Assert-Check ($report.lineLengths.bucket -eq 10 -and $report.lineLengths.over -eq 1) "The lines over the buckets are $($report.lineLengths.over), not 1."

		$ruleIds = @($report.rules.PSObject.Properties.Name)
		Assert-Check (($ruleIds -join ',') -ceq (($levelIds | Sort-Object { $_ } -CaseSensitive) -join ',')) 'The rules of the file are not exactly the rules of the levels, with a zero entry for each rule that found nothing.'

		# By hand, each half of a pair finds the places that follow the other half.
		$expectedFindings = [ordered]@{
			ZA0101 = 1; ZA0102 = 1
			ZA0651 = 1; ZA0652 = 1
			ZA0198 = 1; ZA0199 = 1
		}

		foreach ($id in $expectedFindings.Keys) {
			$found = if ($ruleIds -contains $id) { $report.rules.$id.findings } else { -1 }
			Assert-Check ($found -eq $expectedFindings[$id]) "$id found $found places, not $($expectedFindings[$id])."
		}

		Assert-Check (@($report.receivers).Count -eq 0 -or @($report.receivers).Count -le 5) 'The survey file holds more than five receivers.'
	}

	$after = Get-FileSnapshot $fixture
	Assert-Check (($before -join "`n") -ceq ($after -join "`n")) 'The survey changed a file of the fixture, other than the file it writes.'
	Assert-Check (-not (Test-Path -LiteralPath (Join-Path $fixture 'bin/Debug'))) 'The survey wrote build output into the bin directory of the project.'
	Assert-Check (@(Get-ScriptTempDirectory).Count -eq $tempBefore.Count) 'The survey left a temporary directory behind.'

	# A rule the codebase turns off is absent from the file with its partner, because a rule that is off reports nothing whatever the code does.
	# One rule is set off in the .editorconfig, one in a .globalconfig that outranks the survey's config, and one in NoWarn.
	$off = Join-Path $work 'off'
	New-Fixture $off
	Add-Content -LiteralPath (Join-Path $off '.editorconfig') -Value "dotnet_diagnostic.ZA0102.severity = none # off`ndotnet_diagnostic.ZA0016.severity = none`n`n[*.md]`ndotnet_diagnostic.ZA0111.severity = none"
	Write-TestFile (Join-Path $off '.globalconfig') "is_global = true`ndotnet_diagnostic.ZA0651.severity = none`n"
	Write-TestFile (Join-Path $off 'tests/.editorconfig') "[*.cs]`ndotnet_diagnostic.ZA0121.severity = none`ndotnet_diagnostic.ZA1103.severity = none`n"
	Write-TestFile (Join-Path $off 'tests/T.cs') "namespace Fixture;`n`npublic class T`n{`n}`n"

	# The survey report is off for tests/ by its severity and for Keyed.cs by its key, so neither counts, and the run says which project does it.
	Add-Content -LiteralPath (Join-Path $off '.editorconfig') -Value "`n[Keyed.cs]`nstanza_survey = false"
	Write-TestFile (Join-Path $off 'Keyed.cs') "namespace Fixture;`n`npublic class Keyed`n{`n}`n"
	$project = Join-Path $off 'Probe.csproj'
	[System.IO.File]::WriteAllText($project, ([System.IO.File]::ReadAllText($project) -replace '<Nullable>enable</Nullable>', '<Nullable>enable</Nullable><NoWarn>$(NoWarn);ZA0198</NoWarn><NoWarn Condition="false">$(NoWarn);ZA0141</NoWarn><!-- <NoWarn>ZA0161</NoWarn> -->'))

	$run = Invoke-SurveyScript -Arguments @('-Solution', 'Probe.slnx') -WorkingDirectory $off

	Assert-Check ($run.ExitCode -eq 0) "The survey of the fixture with rules turned off exited with $($run.ExitCode).`n$($run.Output)"

	foreach ($line in @('turns off ZA0102 in at least part of the code', 'turns off ZA0651 in at least part of the code', 'turns off ZA0198 in at least part of the code', 'turns off ZA0121 in at least part of the code', 'turns off ZA0016 in at least part of the code')) {
		Assert-Check ($run.Output -match [regex]::Escape($line)) "The survey does not say '$line'.`n$($run.Output)"
	}

	Assert-Check ($run.Output -match 'Probe \(net8\.0\) turns off ZA0102 in at least part of the code, so the survey leaves it out, and ZA0101, its partner, with it') 'The warning does not name the project, the rule, where it is off and the partner left out with it.'
	Assert-Check ($run.Output.Contains('The survey leaves stanza_commented_sibling_scope out, because ZA0016, a rule that it changes, is off in at least part of the code.')) "The survey does not say that the key of a rule that is off is left out.`n$($run.Output)"
	Assert-Check ($run.Output -match 'Probe \(net8\.0\) turns off ZA1103, the survey report, in at least part of the code, so the survey leaves out the files there') "The survey does not warn that ZA1103 is off for tests/, naming the project.`n$($run.Output)"
	Assert-Check ($run.Output -match 'Probe \(net8\.0\) turns off stanza_survey for 1 file, so the survey leaves it out') "The survey does not warn that Keyed.cs turns the key off, naming the project.`n$($run.Output)"

	if (Test-Path -LiteralPath (Join-Path $off 'stanza-survey.json')) {
		$offReport = [System.IO.File]::ReadAllText((Join-Path $off 'stanza-survey.json')) | ConvertFrom-Json
		$offIds = @($offReport.rules.PSObject.Properties.Name)

		Assert-Check ($offReport.files -eq 2) "The survey with the report off for tests/ and Keyed.cs counted $($offReport.files) files, not A.cs and B.cs."

		# Off: ZA0102 (an .editorconfig line with a comment), ZA0651 (a .globalconfig), ZA0198 (NoWarn), ZA0121 (tests/ only), ZA0016 (an .editorconfig line, with no partner).
		# The compiler's log does not say how much of the code each covers.
		$absent = @('ZA0016', 'ZA0101', 'ZA0102', 'ZA0651', 'ZA0652', 'ZA0198', 'ZA0199', 'ZA0121', 'ZA0122')

		# A line for another file type, a NoWarn that its condition cancels and one in an XML comment turn nothing off.
		$present = @('ZA0001', 'ZA0111', 'ZA0112', 'ZA0141', 'ZA0142', 'ZA0161', 'ZA0162')

		Assert-Check (@($offIds | Where-Object { $absent -contains $_ }).Count -eq 0) "The file still holds a rule that is off or its partner: $(@($offIds | Where-Object { $absent -contains $_ }) -join ',')."
		Assert-Check (@($present | Where-Object { $offIds -notcontains $_ }).Count -eq 0) "The file lost a rule that nothing turns off: $(@($present | Where-Object { $offIds -notcontains $_ }) -join ',')."
		Assert-Check ($offIds.Count -eq $levelIds.Count - $absent.Count) "The file holds $($offIds.Count) rules, not the $($levelIds.Count - $absent.Count) that are not off or a partner of one."

		# A key whose rule is off is absent, and the keys of the other rules stay.
		$offKeys = @($offReport.variants.PSObject.Properties.Name)

		Assert-Check ($offKeys -notcontains 'stanza_commented_sibling_scope' -and $offKeys -contains 'stanza_declaration_shapes' -and $offKeys -contains 'stanza_multi_line_member_part') "The settings of the file are $($offKeys -join ','): the key of the rule that is off stays, or the key of a rule that is on is gone."
	}
	else {
		Assert-Check $false "The survey with rules turned off wrote no file.`n$($run.Output)"
	}

	# A #pragma around one finding and a SuppressMessage hide single findings, which the log still holds and the survey counts,
	# so the rules stay in the file with their partners. Here ZA0101 is suppressed for Second and ZA0198 for both IsEmpty methods, so the place it judges is covered whichever one it is.
	$inSource = Join-Path $work 'in-source'
	New-Fixture $inSource
	$sourceFile = Join-Path $inSource 'A.cs'
	$sourceText = [System.IO.File]::ReadAllText($sourceFile)
	$sourceText = $sourceText.Replace("`tpublic int Second`n", "#pragma warning disable ZA0101`n`tpublic int Second`n").Replace("`t`t`t_b = value;`n`t`t}`n`t}`n", "`t`t`t_b = value;`n`t`t}`n`t}`n#pragma warning restore ZA0101`n")
	$sourceText = $sourceText.Replace("`tpublic bool IsEmpty", "`t[System.Diagnostics.CodeAnalysis.SuppressMessage(`"Stanza.Style`", `"ZA0198`")]`n`tpublic bool IsEmpty")
	Write-TestFile $sourceFile $sourceText
	Assert-Check ($sourceText.Contains('#pragma warning restore ZA0101') -and $sourceText.Contains('SuppressMessage')) 'The in-source fixture did not get its #pragma and its SuppressMessage.'

	$run = Invoke-SurveyScript -Arguments @('-Solution', 'Probe.slnx') -WorkingDirectory $inSource

	Assert-Check ($run.ExitCode -eq 0) "The survey of the fixture with in-source suppressions exited with $($run.ExitCode).`n$($run.Output)"
	Assert-Check ($run.Output -notmatch 'turns off') "The survey leaves a rule out because of a #pragma or a SuppressMessage.`n$($run.Output)"

	if (Test-Path -LiteralPath (Join-Path $inSource 'stanza-survey.json')) {
		$inSourceReport = [System.IO.File]::ReadAllText((Join-Path $inSource 'stanza-survey.json')) | ConvertFrom-Json
		$inSourceIds = @($inSourceReport.rules.PSObject.Properties.Name)

		Assert-Check (($inSourceIds -join ',') -ceq (($levelIds | Sort-Object { $_ } -CaseSensitive) -join ',')) "The file lost a rule to an in-source suppression: $(@($levelIds | Where-Object { $inSourceIds -notcontains $_ }) -join ',')."

		foreach ($id in @('ZA0101', 'ZA0102', 'ZA0198', 'ZA0199')) {
			$found = if ($inSourceIds -contains $id) { $inSourceReport.rules.$id.findings } else { -1 }
			Assert-Check ($found -eq 1) "$id found $found places with an in-source suppression, not 1: the log still holds the suppressed finding."
		}
	}
	else {
		Assert-Check $false "The survey with in-source suppressions wrote no file.`n$($run.Output)"
	}

	# The fixture exercises each variant, with some settings pinned in Locked.cs.
	# By hand: the scope `blocks` leaves the two comments and the documentation comment of the list without a finding where `all` finds each of them.
	# A wrapped signature with an expression body is as `body` and `both` want it, and `either` and `signature` find it.
	# A region without padding inside is as `tight` wants it, and `padded` finds the two gaps inside.
	# A conditional block with padding inside is as `padded` wants it, and `tight` finds the four gaps. The suppression key has no place.
	# One place follows `merge` even with ZA0003 on. Under `split` ZA0002 owns the gap.
	$variants = Join-Path $work 'variants'
	New-Fixture $variants

	$conditional = "#if TRACE`n`n`tprivate int {0};`n`n#else`n`n`tprivate int {1};`n`n#endif"

	Write-TestFile (Join-Path $variants 'Variants.cs') @"
namespace Fixture;

public class Options
{
	public string? Name { get; set; }
	public int Count { get; set; }
	public int Size { get; set; }
	public int Other { get; set; }
	public int Tag { get; set; }
}

public class Variants
{
	public void Run()
	{
		base.ToString();

		_total = 1;
		base.GetHashCode();
	}

	public static System.Text.StringBuilder Clean(System.Text.StringBuilder result)
	{
		result.Clear();
		result.Append(1);
		return result;
	}

	public int Count()
	{
		_total = 1;

		Run();
		return _total;
	}

	public static Options Build()
	{
		return new Options
		{
			Name = "a",
			// Count = 2,
			Size = 3,
			// Extra
			Other = 4,
			/// <summary>The tag.</summary>
			Tag = 5,
		};
	}

	public static int WrappedSignature(
		int first,
		int second
	) => first + second;

	private static (int, int) Read() => (1, 2);

	public static int Shapes()
	{
		var (first, second) = Read();
		var count = 2;
		var limit = 4;

		return first + second + count + limit;
	}

	private int _total;

#region Fields
	private int _count;
#endregion

	private int _trace;

$($conditional -f '_traced', '_untraced')

	private int _sum;
}
"@

	Write-TestFile (Join-Path $variants 'Locked.cs') @"
namespace Fixture;

public class Locked
{
	public int Read(bool skip)
	{
		if (skip) return 0;
		base.ToString();
		return 1;
	}

	private int _total;

$($conditional -f '_traced', '_untraced')

	private int _sum;
}
"@

	# The base call owns the gap above the return except at closing. That change belongs to base calls alone.
	Add-Content -LiteralPath (Join-Path $variants '.editorconfig') -Value "`n[Locked.cs]`nstanza_conditional_block_padding = tight`nstanza_return_gaps = unrelated"

	$variantSnapshot = Get-FileSnapshot $variants
	$run = Invoke-SurveyScript -Arguments @('-Solution', 'Probe.slnx') -WorkingDirectory $variants

	Assert-Check ($run.ExitCode -eq 0) "The survey of the fixture that follows other values than the default exited with $($run.ExitCode).`n$($run.Output)"

	# The padding keys each need a separate build, as do the non-default return settings.
	Assert-Check ($run.Output -match 'Build G at level none' -and $run.Output -notmatch 'Build H') "The survey did not run seven builds.`n$($run.Output)"
	Assert-Check ($run.Output -match 'Build C at level none: the rules of build A, with stanza_commented_sibling_scope at blocks') 'Build C does not say which keys it sets.'

	if (Test-Path -LiteralPath (Join-Path $variants 'stanza-survey.json')) {
		$variantReport = [System.IO.File]::ReadAllText((Join-Path $variants 'stanza-survey.json')) | ConvertFrom-Json

		# Only Variants.cs contributes return gaps. The base call in Locked.cs adds a gap at both and opening.
		$expectedKeys = [ordered]@{
			stanza_commented_sibling_scope = @{ Places = 3; Counts = 'all=3,blocks=0' }
			stanza_declaration_shapes = @{ Places = 1; Counts = 'split=1,merge=0' }
			stanza_multi_line_member_part = @{ Places = 1; Counts = 'either=1,body=0,signature=1,both=0' }
			stanza_base_call_gaps = @{ Places = 2; Counts = 'both=2,opening=1,closing=1' }
			stanza_return_gaps = @{ Places = 2; Counts = 'multiline=1,multiline_or_unrelated=2,unrelated=1' }
			stanza_region_padding = @{ Places = 2; Counts = 'padded=2,tight=0' }
			stanza_conditional_block_padding = @{ Places = 4; Counts = 'tight=4,padded=0' }
			stanza_suppression_block_padding = @{ Places = 0; Counts = 'tight=0,padded=0' }
		}

		Assert-Check ($variantReport.format -eq 2) 'The file of the variants fixture is not format 2.'
		Assert-Check ((@($variantReport.variants.PSObject.Properties.Name) -join ',') -ceq ($expectedKeys.Keys -join ',')) "The settings of the file are $(@($variantReport.variants.PSObject.Properties.Name) -join ','), not those of the table in its order."

		foreach ($key in $expectedKeys.Keys) {
			$entry = $variantReport.variants.$key

			if ($null -eq $entry) {
				Assert-Check $false "$key is absent from the file."

				continue
			}

			$counts = @($entry.values.PSObject.Properties | ForEach-Object { "$($_.Name)=$($_.Value.findings)" }) -join ','
			Assert-Check ($entry.places -eq $expectedKeys[$key].Places -and $counts -ceq $expectedKeys[$key].Counts) "$key counted $($entry.places) places with $counts, not $($expectedKeys[$key].Places) with $($expectedKeys[$key].Counts)."
		}

		# Each value holds the rules its key changes, in the order of the table, with the findings and the followed places of its own build.
		# The other files of the fixture add the same counts to every value, so the values are compared by the difference.
		# By hand: ZA0016 finds the three comments under `all`, the documentation comment among them, as C# documents no list element, and none under `blocks`;
		# ZA0401 finds the two gaps under `padded` and none under `tight`;
		# ZA0002 finds the deconstruction run under `split` and not under `merge`, and follows it under both; ZA0301 finds the wrapped signature under `either` and not under `body`.
		$tableRules = @{}

		foreach ($variant in @(Get-VariantList)) {
			$tableRules[$variant.Key] = $variant.Rules -join ','
		}

		foreach ($key in $expectedKeys.Keys) {
			foreach ($value in @($variantReport.variants.$key.values.PSObject.Properties)) {
				$names = @($value.Value.rules.PSObject.Properties.Name) -join ','
				Assert-Check ($names -ceq $tableRules[$key]) "$key at $($value.Name) holds the rules $names, not those of the table, $($tableRules[$key])."
			}
		}

		$expectedRules = @(
			, @('stanza_commented_sibling_scope', 'ZA0016', 'all', 'blocks', 3, $false)
			, @('stanza_region_padding', 'ZA0401', 'padded', 'tight', 2, $false)
			, @('stanza_declaration_shapes', 'ZA0002', 'split', 'merge', 1, $true)
			, @('stanza_multi_line_member_part', 'ZA0301', 'either', 'body', 1, $false)
		)

		foreach ($expected in $expectedRules) {
			$key, $rule, $more, $less, $difference, $follows = $expected
			$higher = $variantReport.variants.$key.values.$more.rules.$rule
			$lower = $variantReport.variants.$key.values.$less.rules.$rule
			Assert-Check ($higher.findings - $lower.findings -eq $difference) "$rule finds $($higher.findings) places under $more and $($lower.findings) under $less of $key, not $difference more."

			$followedHigher = $higher.PSObject.Properties['followed']
			$followedLower = $lower.PSObject.Properties['followed']
			Assert-Check ((($null -ne $followedHigher) -eq $follows) -and (($null -ne $followedLower) -eq $follows)) "$rule of $key reports followed places in the file as $(($null -ne $followedHigher)) and $(($null -ne $followedLower)), not $follows."

			if ($follows) {
				Assert-Check ($followedHigher.Value -eq $followedLower.Value -and $followedHigher.Value -gt 0) "$rule follows $($followedHigher.Value) places under $more and $($followedLower.Value) under $less of $key, which are one count above zero."
			}
		}

		# The pair counts are those of the default builds, which the variant builds leave alone.
		Assert-Check ($variantReport.files -eq 4) "The survey of the variants fixture counted $($variantReport.files) files, not 4."
	}
	else {
		Assert-Check $false "The survey of the variants fixture wrote no file.`n$($run.Output)"
	}

	Assert-Check (($variantSnapshot -join "`n") -ceq ((Get-FileSnapshot $variants) -join "`n")) 'The survey of the variants fixture changed a file.'
	Assert-Check (@(Get-ScriptTempDirectory).Count -eq $tempBefore.Count) 'The survey of the variants fixture left a temporary directory behind.'

	# A codebase that sets CustomAfterDirectoryBuildTargets cannot be surveyed yet, because the property holds one file and the survey's would replace it.
	$chained = Join-Path $work 'chained'
	New-Fixture $chained
	Write-TestFile (Join-Path $chained 'Directory.Build.props') '<Project><PropertyGroup><CustomAfterDirectoryBuildTargets>$(MSBuildThisFileDirectory)own.targets</CustomAfterDirectoryBuildTargets></PropertyGroup></Project>'
	Write-TestFile (Join-Path $chained 'own.targets') '<Project><PropertyGroup><OwnMark>own</OwnMark></PropertyGroup></Project>'
	$chainedSnapshot = Get-FileSnapshot $chained

	$run = Invoke-SurveyScript -Arguments @('-Solution', 'Probe.slnx') -WorkingDirectory $chained

	Assert-Check ($run.ExitCode -ne 0 -and $run.Output -match 'Probe\.csproj sets CustomAfterDirectoryBuildTargets' -and $run.Output -match "can't run on this codebase yet") "The survey of a codebase that sets CustomAfterDirectoryBuildTargets does not refuse and name the project.`n$($run.Output)"
	Assert-Check ($run.Output -notmatch 'Build A') 'The survey of a codebase that sets CustomAfterDirectoryBuildTargets started a build.'
	Assert-Check (-not (Test-Path -LiteralPath (Join-Path $chained 'stanza-survey.json'))) 'A refused survey wrote a stanza-survey.json.'
	Assert-Check (($chainedSnapshot -join "`n") -ceq ((Get-FileSnapshot $chained) -join "`n")) 'A refused survey changed a file.'
	Assert-Check (-not (Test-Path -LiteralPath (Join-Path $chained 'obj'))) 'A refused survey restored or built the project.'
	Assert-Check (@(Get-ScriptTempDirectory).Count -eq $tempBefore.Count) 'A refused survey left a temporary directory behind.'

	# A codebase that turns the survey report off names no file the analyzers read, so the run stops and writes no file.
	$silent = Join-Path $work 'silent'
	New-Fixture $silent
	Add-Content -LiteralPath (Join-Path $silent '.editorconfig') -Value 'dotnet_diagnostic.ZA1103.severity = none'

	$run = Invoke-SurveyScript -Arguments @('-Solution', 'Probe.slnx') -WorkingDirectory $silent

	Assert-Check ($run.ExitCode -ne 0 -and $run.Output -match 'ZA1103 named no file') "The survey of a codebase that turns ZA1103 off does not stop and say that the report named no file.`n$($run.Output)"
	Assert-Check (-not (Test-Path -LiteralPath (Join-Path $silent 'stanza-survey.json'))) 'A survey whose report named no file wrote a stanza-survey.json.'
	Assert-Check (@(Get-ScriptTempDirectory).Count -eq $tempBefore.Count) 'A survey whose report named no file left a temporary directory behind.'

	# Stamp.cs is written to the intermediate directory of each build, which lies outside the solution,
	# so the builds differ there and nowhere that counts.
	# Lined.cs and Moved.cs open with a #line directive, to a relative name,
	# and to a file of the solution that does not exist, and each still counts as itself.
	$mapped = Join-Path $work 'mapped'
	New-Fixture $mapped
	Write-TestFile (Join-Path $mapped 'Lined.cs') "#line 1 `"Elsewhere.txt`"`nnamespace Fixture;`n`npublic class Lined`n{`n}`n"
	Write-TestFile (Join-Path $mapped 'Moved.cs') "#line 1 `"$(Join-Path $mapped 'Missing.cs')`"`nnamespace Fixture;`n`npublic class Moved`n{`n}`n"
	$stampTarget = @'
	<Target Name="WriteStamp" BeforeTargets="CoreCompile">
		<WriteLinesToFile File="$(IntermediateOutputPath)Stamp.cs" Lines="namespace Fixture%3B public static class Stamp { }" Overwrite="true" />
		<ItemGroup>
			<Compile Include="$(IntermediateOutputPath)Stamp.cs" />
		</ItemGroup>
	</Target>
</Project>
'@
	$mappedProject = Join-Path $mapped 'Probe.csproj'
	[System.IO.File]::WriteAllText($mappedProject, ([System.IO.File]::ReadAllText($mappedProject).Replace('</Project>', $stampTarget.Replace("`r`n", "`n"))))

	$run = Invoke-SurveyScript -Arguments @('-Solution', 'Probe.slnx') -WorkingDirectory $mapped

	Assert-Check ($run.ExitCode -eq 0) "The survey of a solution that compiles a file of its intermediate directory, or opens files with #line, exited with $($run.ExitCode).`n$($run.Output)"

	if (Test-Path -LiteralPath (Join-Path $mapped 'stanza-survey.json')) {
		$mappedReport = [System.IO.File]::ReadAllText((Join-Path $mapped 'stanza-survey.json')) | ConvertFrom-Json

		Assert-Check ($mappedReport.files -eq 4) "The survey with Stamp.cs, Lined.cs and Moved.cs counted $($mappedReport.files) files, not A.cs, B.cs, Lined.cs and Moved.cs."
	}
	else {
		Assert-Check $false "The survey with Stamp.cs, Lined.cs and Moved.cs wrote no file.`n$($run.Output)"
	}

	# A solution that does not build fails the run, writes no file and still removes its temporary files.
	$broken = Join-Path $work 'broken'
	New-Fixture $broken
	Write-TestFile (Join-Path $broken 'Broken.cs') "namespace Fixture;`n`npublic class Broken { this does not compile }`n"

	$run = Invoke-SurveyScript -Arguments @('-Solution', 'Probe.slnx') -WorkingDirectory $broken

	Assert-Check ($run.ExitCode -ne 0) 'The survey of a solution that does not build exited with 0.'
	Assert-Check ($run.Output -match 'Build A of .* failed') "The survey of a solution that does not build does not say that the build failed.`n$($run.Output)"
	Assert-Check (-not (Test-Path -LiteralPath (Join-Path $broken 'stanza-survey.json'))) 'A failed survey wrote a stanza-survey.json.'
	Assert-Check (@(Get-ScriptTempDirectory).Count -eq $tempBefore.Count) 'A failed survey left a temporary directory behind.'

	# -----------------------------------------------------------------------------------------------------------------
	# The check
	# -----------------------------------------------------------------------------------------------------------------

	function New-CheckRepository {
		param([string] $Directory)

		New-Fixture (Join-Path $Directory 'src')
		Write-TestFile (Join-Path $Directory '.gitignore') "bin/`nobj/`n"

		$null = Invoke-TestGit $Directory @('init', '-q')
		$null = Invoke-TestGit $Directory @('add', '-A')
		$null = Invoke-TestGit $Directory @('commit', '-q', '-m', 'Start')
	}

	function Get-WorktreeState {
		param([string] $Directory)

		$worktrees = @(Invoke-TestGit $Directory @('worktree', 'list')).Count
		$branches = @(Invoke-TestGit $Directory @('branch', '--list', 'stanza-survey-check-*')).Count

		return "$worktrees worktrees, $branches check branches"
	}

	$proposal = Join-Path $work 'stanza-proposal.editorconfig'
	Write-TestFile $proposal "[*.cs]`ndotnet_diagnostic.ZA0102.severity = suggestion`ndotnet_diagnostic.ZA0651.severity = none`n"

	# A stand-in for stanza-format records how it was called, and edits files, so the numbers of the check are known without a formatter.
	$standIn = Join-Path $work 'stand-in.ps1'

	Write-TestFile $standIn @'
param([Parameter(ValueFromRemainingArguments = $true)] $Rest)

$log = Join-Path $env:SURVEY_TEST_LOG 'runs.txt'
$editorConfig = if (Test-Path -LiteralPath '.editorconfig') { [System.IO.File]::ReadAllText('.editorconfig') } else { '<none>' }
$level = if ($env:CustomAfterDirectoryBuildTargets) { [System.IO.File]::ReadAllText($env:CustomAfterDirectoryBuildTargets) -replace '\s+', '' } else { '<unset>' }

Add-Content -LiteralPath $log -Value ("RUN args=$($Rest -join ' ') dir=$((Get-Location).ProviderPath.Replace('\', '/').Split('/')[-1]) level=$level")
Add-Content -LiteralPath $log -Value ("EDITORCONFIG " + ($editorConfig -replace "`r?`n", '|'))

# MSBuild itself says which level and formatter the projects get, with the directory's own Directory.Build.targets in play.
if ($env:SURVEY_TEST_PROPS) {
	$evaluated = (dotnet msbuild Probe.csproj -nologo -getProperty:StanzaLevel -getProperty:StanzaFormatter | Out-String | ConvertFrom-Json).Properties
	Add-Content -LiteralPath $log -Value ("PROPS level=$($evaluated.StanzaLevel) formatter=$($evaluated.StanzaFormatter)")
}

# A run that fails before its settle check says nothing, and the code it names is the one the test sets.
if ($env:SURVEY_TEST_FAIL) {
	exit ([int] $env:SURVEY_TEST_FAIL)
}

$a = [System.IO.File]::ReadAllText('A.cs')
$b = [System.IO.File]::ReadAllText('B.cs')

# The proposal run is the one that sees the proposal in the .editorconfig.
if ($editorConfig -match 'ZA0651') {
	# The proposal run adds two lines to A.cs and removes the line of B.cs that holds Medium.
	[System.IO.File]::WriteAllText('A.cs', $a + "// one`n// two`n")
	[System.IO.File]::WriteAllText('B.cs', (($b -split "`n") | Where-Object { $_ -notmatch 'Medium' }) -join "`n")
}
else {
	# The baseline run adds a line to B.cs, which no result counts.
	[System.IO.File]::WriteAllText('B.cs', $b + "// baseline`n")
}

# A run that formats and then finds work its steps cannot settle prints the line of its settle check and exits with 1.
if ($env:SURVEY_TEST_SETTLE) {
	Write-Output 'Checking the formatted files, so a run that did not settle says so.'
	exit 1
}

exit 0
'@

	$standInArguments = "$shell,-NoProfile,-NonInteractive,-File,$standIn"

	$repository = Join-Path $work 'repository'
	New-CheckRepository $repository

	$logDirectory = Join-Path $work 'log'
	$null = New-Item -ItemType Directory -Path $logDirectory
	$env:SURVEY_TEST_LOG = $logDirectory

	# A different worktree can be temporarily unavailable. Its registration must survive the check.
	$offline = Join-Path $work 'offline'
	$null = Invoke-TestGit $repository @('worktree', 'add', '-q', '--detach', $offline, 'HEAD')
	[System.IO.Directory]::Move($offline, (Join-Path $work 'parked'))

	$hooks = Join-Path $work 'hooks'
	$hookLog = Join-Path $logDirectory 'hooks.txt'
	foreach ($name in 'post-checkout', 'prepare-commit-msg', 'post-commit') {
		$hook = Join-Path $hooks $name
		Write-TestFile $hook ("#!/bin/sh`n" + "echo $name " + '>> "$SURVEY_TEST_LOG/hooks.txt"')
		if (-not $caseInsensitivePaths) {
			[System.IO.File]::SetUnixFileMode($hook, 'UserRead, UserWrite, UserExecute')
		}
	}
	$null = Invoke-TestGit $repository @('config', 'core.hooksPath', $hooks)

	$srcDirectory = Join-Path $repository 'src'
	$snapshot = Get-FileSnapshot $repository
	$state = Get-WorktreeState $repository

	# Only this snapshot compares Git's wording with the English example on the Check screen.
	$previousLocale = $env:LC_ALL
	$previousLanguage = $env:LANGUAGE
	try {
		$env:LC_ALL = 'C'
		$env:LANGUAGE = 'C'
		$run = Invoke-SurveyScript -Arguments @('-Check', '-Proposal', $proposal, '-StanzaFormat', $standInArguments) -WorkingDirectory $srcDirectory
	}
	finally {
		$env:LC_ALL = $previousLocale
		$env:LANGUAGE = $previousLanguage
	}

	Assert-Check ($run.ExitCode -eq 0) "The check with the stand-in exited with $($run.ExitCode).`n$($run.Output)"

	$expectedOutput = @(
		'Committed the baseline: stanza-format --all at level none'
		'Committed the proposal: stanza-format --all with stanza-proposal.editorconfig'
		'git diff --shortstat baseline proposal'
		'2 files changed, 2 insertions(+), 1 deletion(-)'
		'Result: 3 lines in 2 files'
	)

	Assert-Check (($run.Output -split "`n" | ForEach-Object { $_.TrimEnd() }) -join "`n" -ceq ($expectedOutput -join "`n")) "The check printed other lines than the Check screen shows.`n--- expected`n$($expectedOutput -join "`n")`n--- printed`n$($run.Output)"

	$runs = @([System.IO.File]::ReadAllLines((Join-Path $logDirectory 'runs.txt')))

	Assert-Check ($runs.Count -eq 4) "The stand-in ran $($runs.Count / 2) times, not twice."

	if ($runs.Count -eq 4) {
		Assert-Check ($runs[0] -ceq 'RUN args=--all dir=src level=<Project><PropertyGroup><StanzaLevel>none</StanzaLevel></PropertyGroup></Project>') "The baseline run is not 'stanza-format --all' in the solution directory at level none: $($runs[0])"
		Assert-Check ($runs[2] -ceq 'RUN args=--all dir=src level=<unset>') "The proposal run is not 'stanza-format --all' without a level: $($runs[2])"

		$original = ([System.IO.File]::ReadAllText((Join-Path $srcDirectory '.editorconfig')) -replace "`r?`n", '|')
		$proposalText = ([System.IO.File]::ReadAllText($proposal) -replace "`r?`n", '|')

		Assert-Check ($runs[1] -ceq "EDITORCONFIG $original") 'The baseline run does not see the .editorconfig of the repository as it is.'
		Assert-Check ($runs[3] -ceq "EDITORCONFIG $original|$proposalText") "The proposal run does not see the proposal appended to the .editorconfig: $($runs[3])"
	}

	Assert-Check (($snapshot -join "`n") -ceq ((Get-FileSnapshot $repository) -join "`n")) 'The check changed a file of the repository.'
	Assert-Check ((Get-WorktreeState $repository) -ceq $state) "The check left a worktree or a branch behind: $(Get-WorktreeState $repository), not $state."
	Assert-Check (@(Get-ScriptTempDirectory).Count -eq $tempBefore.Count) 'The check left a temporary directory behind.'

	Assert-Check (-not (Test-Path -LiteralPath $hookLog)) 'The check ran a repository hook.'
	$null = Invoke-TestGit $repository @('checkout', '-q', '--detach', 'HEAD')
	$null = Invoke-TestGit $repository @('commit', '-q', '--allow-empty', '-m', 'Exercise the hooks')
	Assert-Check (([System.IO.File]::ReadAllLines($hookLog) -join ',') -ceq 'post-checkout,prepare-commit-msg,post-commit') 'An ordinary checkout or commit missed a hook.'

	# A local solution can name tracked projects even though its own directory is absent from HEAD.
	$ignored = Join-Path $repository 'local'
	Write-TestFile (Join-Path $repository '.git/info/exclude') '/local/'
	Write-TestFile (Join-Path $ignored 'Local.slnx') '<Solution><Project Path="../src/Probe.csproj" /></Solution>'
	$snapshot = Get-FileSnapshot $repository
	$env:SURVEY_TEST_FAIL = '2'
	$run = Invoke-SurveyScript -Arguments @('-Check', '-Proposal', $proposal, '-StanzaFormat', $standInArguments) -WorkingDirectory $ignored
	Remove-Item Env:\SURVEY_TEST_FAIL
	Assert-Check ($run.ExitCode -ne 0 -and $run.Output.Contains('absent from HEAD')) "The check missed an ignored directory.`n$($run.Output)"
	Assert-Check (@([System.IO.File]::ReadAllLines((Join-Path $logDirectory 'runs.txt'))).Count -eq 4) 'The check ran the formatter from an ignored directory.'
	Assert-Check (($snapshot -join "`n") -ceq ((Get-FileSnapshot $repository) -join "`n")) 'The refused check changed a file of the repository.'

	# Local tool discovery runs inside the temporary tree. No SDK command runs in this fixture.
	& {
		$local = Join-Path $work 'local'
		$src = Join-Path $local 'src'
		$manifest = Join-Path $src '.config/dotnet-tools.json'
		$contents = '{"version":1,"isRoot":true,"tools":{"nickelony.stanza.format":{"version":"1.0.0","commands":["stanza-format"]}}}'
		Write-TestFile $manifest $contents
		Write-TestFile (Join-Path $src 'Probe.slnx') '<Solution />'
		$null = Invoke-TestGit $local @('init', '-q')
		$null = Invoke-TestGit $local @('add', '-A')
		$null = Invoke-TestGit $local @('commit', '-q', '-m', 'Nested tool')

		$StanzaFormat = @()
		$calls = New-Object System.Collections.Generic.List[string]
		$restoreExit = 0

		$onPath = $false
		function Get-Command { $args[0] -eq 'git' -or $onPath }

		function dotnet {
			if ($args[0] -eq 'sln') {
				return
			}

			$calls.Add("$($args -join ' ') in $((Get-Location).ProviderPath)")
			$global:LASTEXITCODE = $restoreExit
		}

		Push-Location -LiteralPath $src
		try {
			Invoke-Check -ProposalPath $proposal
		}
		finally {
			Pop-Location
		}

		Assert-Check ($calls.Count -eq 3 -and $calls[0] -match 'tool restore --tool-manifest (.*[\\/]worktree[\\/]src)[\\/]\.config[\\/]dotnet-tools.json in \1$') "Wrong manifest or restore directory: $calls"
		Assert-Check (@($calls | Where-Object { $_ -match '^tool run stanza-format -- --all in .*?[\\/]worktree[\\/]src$' }).Count -eq 2) "Both runs need the nested tool: $calls"

		$calls.Clear()
		Write-TestFile (Join-Path $local 'dotnet-tools.json') $contents
		$onPath = $true
		$command = Find-FormatCommand $local $src 'custom,--option'
		Assert-Check (($command -join ' ') -ceq 'custom --option' -and $calls.Count -eq 0) 'An explicit command must take precedence over local tools.'

		$command = Find-FormatCommand $local $src
		Assert-Check ($command -ceq 'stanza-format' -and $calls.Count -eq 0) 'A command on the path must take precedence over local tools.'

		$onPath = $false
		$null = Find-FormatCommand $local $src
		Assert-Check ($calls.Count -eq 1 -and $calls[0].Contains($manifest)) 'The nearest manifest should win.'

		Write-TestFile $manifest $contents.Replace('nickelony.stanza.format', 'other.format').Replace('true', 'false')
		$message = ''
		try {
			$null = Find-FormatCommand $local $src
		}
		catch {
			$message = $_.Exception.Message
		}

		Assert-Check ($message.Contains($manifest) -and $message.Contains('other.format') -and $calls.Count -eq 1) 'The check must refuse a nearer package that provides stanza-format before restoring the parent.'

		Write-TestFile $manifest '{"version":1,"isRoot":true,"tools":{}}'
		foreach ($boundary in $local, $src) {
			$message = ''
			try {
				$null = Find-FormatCommand $boundary $src
			}
			catch {
				$message = $_.Exception.Message
			}

			Assert-Check ($message -match 'neither on the path' -and $calls.Count -eq 1) 'Discovery went beyond isRoot or the worktree.'
			Write-TestFile $manifest '{"version":1,"isRoot":false,"tools":{}}'
		}

		$beforeRestore = (Get-Location).Path
		$restoreExit = 7
		$message = ''
		try {
			$null = Find-FormatCommand $local $src
		}
		catch {
			$message = $_.Exception.Message
		}

		Assert-Check ($message -match 'restore failed with exit code 7' -and (Get-Location).Path -eq $beforeRestore) 'A failed parent restore lost its error or changed directory.'
	}

	& {
		function Invoke-Git {
			param($Directory, $Arguments)

			if ($Arguments -contains '--shortstat') {
				return '2 fichiers modifies, 2 ajouts(+), 1 suppression(-)'
			}

			return @("2`t0`tA.cs", "0`t1`tB.cs")
		}

		$result = (Write-CheckResult '.' 'base' 'proposal' 'src/' 6>&1) -join "`n"
		Assert-Check ($result.Contains('Result: 3 lines in 2 files')) "Translated Git labels changed the counts: $result"
	}

	$count = Measure-CheckDiff @()
	Assert-Check ($count.Files -eq 0 -and $count.Lines -eq 0) 'An empty diff must count nothing.'
	$count = Measure-CheckDiff @("0`t1`tA.cs")
	Assert-Check ($count.Files -eq 1 -and $count.Lines -eq 1) 'A single deletion must count once.'
	$count = Measure-CheckDiff @("0`t0`t{old => new}/A.cs", "-`t-`timage.bin", "2`t1`t`"tab\tand\nnewline.cs`"")
	Assert-Check ($count.Files -eq 3 -and $count.Lines -eq 3) 'A rename and a binary file count as files, and escaped names leave line counts intact.'

	foreach ($bad in 'unexpected', "-`t1`tA.cs", "1`t2`t") {
		$message = ''
		try {
			$null = Measure-CheckDiff @($bad)
		}
		catch {
			$message = $_.Exception.Message
		}

		Assert-Check ($message -match 'Unexpected git diff') "Malformed numstat row accepted: $bad"
	}

	& {
		function Invoke-Git { "?? src/name -> part.cs`0?? src/tab`tand`n" + "newline.cs`0?? ignored.txt`0" }

		$paths = @(Get-UncommittedSourceChange '.')
		Assert-Check ($paths.Count -eq 2 -and $paths[0] -ceq 'src/name -> part.cs' -and $paths[1] -ceq "src/tab`tand`nnewline.cs") 'A file name was split at an arrow, tab or newline.'
	}

	$renamed = Join-Path $work 'renamed'
	New-CheckRepository $renamed
	$null = Invoke-TestGit $renamed @('mv', 'src/A.cs', 'src/old name.bak')
	$run = Invoke-SurveyScript -Arguments @('-Check', '-Proposal', $proposal, '-StanzaFormat', $standInArguments) -WorkingDirectory $renamed
	Assert-Check ($run.ExitCode -ne 0 -and $run.Output.Contains('uncommitted changes') -and $run.Output.Contains('src/A.cs')) 'The check missed a source renamed to a backup.'
	$null = Invoke-TestGit $renamed @('commit', '-q', '-m', 'Keep the backup')
	$null = Invoke-TestGit $renamed @('mv', 'src/old name.bak', 'src/New name.cs')
	Assert-Check ((Get-UncommittedSourceChange $renamed) -ceq 'src/New name.cs') 'The check missed a backup renamed to a source.'

	# A repository with no .editorconfig in the solution directory gets the proposal as the file, and one that sits in a subdirectory is run from there.
	Remove-Item -LiteralPath $logDirectory -Recurse -Force
	$null = New-Item -ItemType Directory -Path $logDirectory

	$bare = Join-Path $work 'bare'
	New-CheckRepository $bare
	$null = Invoke-TestGit $bare @('rm', '-q', 'src/.editorconfig')
	$null = Invoke-TestGit $bare @('commit', '-q', '-m', 'Drop the settings')

	$run = Invoke-SurveyScript -Arguments @('-Check', '-Proposal', $proposal, '-StanzaFormat', $standInArguments) -WorkingDirectory (Join-Path $bare 'src')
	$runs = @([System.IO.File]::ReadAllLines((Join-Path $logDirectory 'runs.txt')))

	Assert-Check ($run.ExitCode -eq 0 -and $run.Output.Contains('Result: 3 lines in 2 files')) "The check of a repository without an .editorconfig failed.`n$($run.Output)"
	Assert-Check ($runs.Count -eq 4 -and $runs[1] -ceq 'EDITORCONFIG <none>' -and $runs[3] -ceq "EDITORCONFIG $((([System.IO.File]::ReadAllText($proposal)) -replace "`r?`n", '|'))") 'The proposal does not become the .editorconfig where the solution directory has none.'

	# The check refuses where it cannot work, and a failed run leaves nothing behind.
	$outside = Join-Path $work 'not-a-repository'
	$null = New-Item -ItemType Directory -Path $outside

	$run = Invoke-SurveyScript -Arguments @('-Check', '-Proposal', $proposal, '-StanzaFormat', $standInArguments) -WorkingDirectory $outside
	Assert-Check ($run.ExitCode -ne 0 -and $run.Output -match 'is not inside a git repository') "The check outside a git repository does not refuse with a clear line.`n$($run.Output)"

	$run = Invoke-SurveyScript -Arguments @('-Check', '-Proposal', (Join-Path $work 'missing.editorconfig'), '-StanzaFormat', $standInArguments) -WorkingDirectory $srcDirectory
	Assert-Check ($run.ExitCode -ne 0 -and $run.Output -match 'does not exist') 'The check with a proposal file that does not exist does not refuse with a clear line.'

	Add-Content -LiteralPath (Join-Path $srcDirectory 'A.cs') -Value '// edited'

	$run = Invoke-SurveyScript -Arguments @('-Check', '-Proposal', $proposal, '-StanzaFormat', $standInArguments) -WorkingDirectory $srcDirectory
	Assert-Check ($run.ExitCode -ne 0 -and $run.Output -match 'uncommitted changes' -and $run.Output -match 'A\.cs') "The check with uncommitted code does not refuse and name the file.`n$($run.Output)"

	$null = Invoke-TestGit $repository @('checkout', '--', 'src/A.cs')

	$env:SURVEY_TEST_FAIL = '2'
	$state = Get-WorktreeState $repository
	$run = Invoke-SurveyScript -Arguments @('-Check', '-Proposal', $proposal, '-StanzaFormat', $standInArguments) -WorkingDirectory $srcDirectory
	Remove-Item Env:\SURVEY_TEST_FAIL

	Assert-Check ($run.ExitCode -ne 0 -and $run.Output -match 'exited with code 2') "A stanza-format that fails does not fail the check.`n$($run.Output)"
	Assert-Check ((Get-WorktreeState $repository) -ceq $state) "A failed check left a worktree or a branch behind: $(Get-WorktreeState $repository)."
	Assert-Check (@(Get-ScriptTempDirectory).Count -eq $tempBefore.Count) 'A failed check left a temporary directory behind.'
	Assert-Check (@(Invoke-TestGit $repository @('status', '--porcelain')).Count -eq 0) 'A failed check left the repository with a change.'

	# The check refuses a codebase that sets CustomAfterDirectoryBuildTargets before it makes a worktree, because its runs pass the level through that property.
	$chainedRepository = Join-Path $work 'chained-repository'
	New-CheckRepository $chainedRepository
	Write-TestFile (Join-Path $chainedRepository 'src/Probe.csproj') $chainedProject
	Write-TestFile (Join-Path $chainedRepository 'src/own.targets') '<Project><PropertyGroup><OwnMark>own</OwnMark></PropertyGroup></Project>'
	$null = Invoke-TestGit $chainedRepository @('add', '-A')
	$null = Invoke-TestGit $chainedRepository @('commit', '-q', '-m', 'Chain')

	$chainedLog = Join-Path $work 'chained-log'
	$null = New-Item -ItemType Directory -Path $chainedLog
	$env:SURVEY_TEST_LOG = $chainedLog
	$state = Get-WorktreeState $chainedRepository
	$run = Invoke-SurveyScript -Arguments @('-Check', '-Proposal', $proposal, '-StanzaFormat', $standInArguments) -WorkingDirectory (Join-Path $chainedRepository 'src')
	$env:SURVEY_TEST_LOG = $logDirectory

	Assert-Check ($run.ExitCode -ne 0 -and $run.Output -match 'Probe\.csproj sets CustomAfterDirectoryBuildTargets') "The check of a codebase that sets CustomAfterDirectoryBuildTargets does not refuse and name the project.`n$($run.Output)"
	Assert-Check (-not (Test-Path -LiteralPath (Join-Path $chainedLog 'runs.txt'))) 'The check of a codebase that sets CustomAfterDirectoryBuildTargets ran stanza-format.'
	Assert-Check ((Get-WorktreeState $chainedRepository) -ceq $state) 'A refused check made a worktree or a branch.'

	# An exit code of 1 that no settle check explains, such as a tool that did not start, fails the check; one that follows the settle check does not.
	$env:SURVEY_TEST_FAIL = '1'
	$run = Invoke-SurveyScript -Arguments @('-Check', '-Proposal', $proposal, '-StanzaFormat', $standInArguments) -WorkingDirectory $srcDirectory
	Remove-Item Env:\SURVEY_TEST_FAIL

	Assert-Check ($run.ExitCode -ne 0 -and $run.Output -match 'exited with code 1') "A stanza-format that exits with 1 and no settle check does not fail the check.`n$($run.Output)"

	$env:SURVEY_TEST_SETTLE = '1'
	$run = Invoke-SurveyScript -Arguments @('-Check', '-Proposal', $proposal, '-StanzaFormat', $standInArguments) -WorkingDirectory $srcDirectory
	Remove-Item Env:\SURVEY_TEST_SETTLE

	Assert-Check ($run.ExitCode -eq 0 -and $run.Output -match 'could not settle' -and $run.Output.Contains('Result: 3 lines in 2 files')) "A run that did not settle, after its settle check, does not report its result with a note.`n$($run.Output)"

	# The solution the check runs on, and the level and the formatter of the proposal, which only MSBuild properties hold.
	Remove-Item -LiteralPath (Join-Path $logDirectory 'runs.txt') -Force

	$run = Invoke-SurveyScript -Arguments @('-Check', '-Proposal', $proposal, '-Solution', 'Probe.slnx', '-Level', 'stanza', '-Formatter', 'csharpier', '-StanzaFormat', $standInArguments) -WorkingDirectory $srcDirectory
	$runs = if (Test-Path -LiteralPath (Join-Path $logDirectory 'runs.txt')) { @([System.IO.File]::ReadAllLines((Join-Path $logDirectory 'runs.txt'))) } else { @() }

	Assert-Check ($run.ExitCode -eq 0 -and $run.Output.Contains('Result: 3 lines in 2 files')) "The check with -Solution, -Level and -Formatter failed.`n$($run.Output)"

	if ($runs.Count -eq 4) {
		Assert-Check ($runs[0] -match '^RUN args=--all .*[\\/]worktree[\\/]src[\\/]Probe\.slnx dir=src level=<Project><PropertyGroup><StanzaLevel>none</StanzaLevel></PropertyGroup></Project>$') "The baseline run is not on the solution of the worktree at level none: $($runs[0])"
		Assert-Check ($runs[2] -match 'level=<Project><PropertyGroup><StanzaLevel>stanza</StanzaLevel><StanzaFormatter>csharpier</StanzaFormatter></PropertyGroup></Project>$') "The proposal run does not carry the level and the formatter: $($runs[2])"
	}
	else {
		Assert-Check $false "The stand-in ran $($runs.Count / 2) times for -Solution, not twice."
	}

	# A Directory.Build.targets of the repository does not beat the level and the formatter of either run.
	$ordered = Join-Path $work 'ordered'
	New-CheckRepository $ordered
	Write-TestFile (Join-Path $ordered 'src/Directory.Build.targets') "<Project>`n`t<PropertyGroup>`n`t`t<StanzaLevel>minimal</StanzaLevel>`n`t`t<StanzaFormatter>csharpier</StanzaFormatter>`n`t</PropertyGroup>`n</Project>`n"
	$null = Invoke-TestGit $ordered @('add', '-A')
	$null = Invoke-TestGit $ordered @('commit', '-q', '-m', 'Set the level and the formatter')
	Remove-Item -LiteralPath (Join-Path $logDirectory 'runs.txt') -Force
	$env:SURVEY_TEST_PROPS = '1'

	$run = Invoke-SurveyScript -Arguments @('-Check', '-Proposal', $proposal, '-Level', 'stanza', '-Formatter', 'stanza-format', '-StanzaFormat', $standInArguments) -WorkingDirectory (Join-Path $ordered 'src')
	Remove-Item Env:\SURVEY_TEST_PROPS
	$runs = if (Test-Path -LiteralPath (Join-Path $logDirectory 'runs.txt')) { @([System.IO.File]::ReadAllLines((Join-Path $logDirectory 'runs.txt'))) } else { @() }

	Assert-Check ($run.ExitCode -eq 0) "The check in a repository with a Directory.Build.targets failed.`n$($run.Output)"
	Assert-Check (@($runs | Where-Object { $_ -ceq 'PROPS level=none formatter=csharpier' }).Count -eq 1) "The baseline run does not get level none, or its Directory.Build.targets changed the level: $(@($runs | Where-Object { $_ -like 'PROPS*' }) -join ' / ')"
	Assert-Check (@($runs | Where-Object { $_ -ceq 'PROPS level=stanza formatter=stanza-format' }).Count -eq 1) "The proposal run does not get the level and the formatter of the switches over a Directory.Build.targets: $(@($runs | Where-Object { $_ -like 'PROPS*' }) -join ' / ')"

	$run = Invoke-SurveyScript -Arguments @('-Check', '-Proposal', $proposal, '-Level', 'extreme', '-StanzaFormat', $standInArguments) -WorkingDirectory $srcDirectory
	Assert-Check ($run.ExitCode -ne 0) 'A level the package does not know is accepted.'

	# Last, the check with the stanza-format of this repository, on code whose result is counted by hand.
	if ($FormatTool) {
		$formatDll = (Resolve-Path -LiteralPath $FormatTool).Path
	}
	else {
		Push-Location (Join-Path $root 'dotnet')

		try {
			& dotnet build 'src/Nickelony.Stanza.Format' -c Release --nologo -v q | Out-Host
		}
		finally {
			Pop-Location
		}

		if ($LASTEXITCODE -ne 0) {
			throw 'Building stanza-format failed.'
		}

		$formatDll = (Get-ChildItem -LiteralPath (Join-Path $root 'dotnet/src/Nickelony.Stanza.Format/bin/Release') -Recurse -Filter 'Nickelony.Stanza.Format.dll' | Select-Object -First 1).FullName
	}

	$real = Join-Path $work 'real'
	New-CheckRepository $real

	# The proposal turns ZA0651 off, so `text == null` stays.
	# ZA0102 removes the blank line between the accessors of First.
	# The default ZA0198 adds a comma after 2 in Without, so git counts one insertion and two deletions in A.cs.
	$run = Invoke-SurveyScript -Arguments @('-Check', '-Proposal', $proposal, '-StanzaFormat', "dotnet,$formatDll") -WorkingDirectory (Join-Path $real 'src')

	Assert-Check ($run.ExitCode -eq 0) "The check with stanza-format exited with $($run.ExitCode).`n$($run.Output)"
	Assert-Check ($run.Output.Contains('Result: 3 lines in 1 file')) "The check with stanza-format did not print 'Result: 3 lines in 1 file'.`n$($run.Output)"
	Assert-Check ((Get-WorktreeState $real) -ceq '1 worktrees, 0 check branches') 'The check with stanza-format left a worktree or a branch behind.'
}
finally {
	Remove-Item Env:\SURVEY_TEST_LOG -ErrorAction SilentlyContinue
	Remove-Item Env:\SURVEY_TEST_FAIL -ErrorAction SilentlyContinue

	if ($cachedPackage -and (Test-Path -LiteralPath $cachedPackage)) {
		Remove-Item -LiteralPath $cachedPackage -Recurse -Force -ErrorAction SilentlyContinue
	}

	Remove-Item -LiteralPath $work -Recurse -Force -ErrorAction SilentlyContinue
}

Complete-Checks
