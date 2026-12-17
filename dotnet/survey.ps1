#Requires -Version 5.1
<#
.SYNOPSIS
	Surveys how a C# codebase already lays out the gaps and constructs Stanza judges, or checks a proposal made from that survey.

.DESCRIPTION
	Survey (the default) builds the solution at level `none` and writes stanza-survey.json beside the solution:
	counts per rule, counts per value of each setting that picks a variant, a line-length histogram and the format version of the file.
	The file holds no code and no path; apart from the rules and settings it counts, the only names in it are the five most-called receivers.
	Receiver names are case-sensitive. Equal counts sort by name in ordinal order.

	- Build A enables the first half of each pair and each rule that has no partner.
	  Build B enables the second half of each pair. Both halves of a pair judge the same places,
	  so the findings of the two builds add up to every place the pair judges.

	- A setting that picks a variant, such as `stanza_region_padding`, has a half for each value it takes.
	  A table in the script holds each key, its values with the default first, and the rules whose findings the values change.
	  Each build after B enables what build A does and sets some of these keys to a value other than the default,
	  so every value is measured beside the same enabled rules as the default is.

	  Two keys that change one rule never share a build, because that rule would report the places of both.
	  A key marked alone in the table also gets a build of its own for each value after the default.
	  For example, a base call can take the gap above a return, so the survey varies return spacing on its own.

	- A rule of a key reports places that no value of the key changes, and those are not the key's.
	  The file counts, for each key, the places where its values disagree, and for each value the places that do not follow it.

	  It also holds, for each value, the findings and the followed places of each rule the key changes, counted in the build of that value.
	  A proposal that takes the value judges those rules by what the code follows under it and not under the default.

	  A key that the .editorconfig of the codebase sets is set the same in every build, so it counts no place,
	  and the proposal writes no line for it: the codebase keeps its own line.
	  A key is left out when a rule it changes is off, as the rules below are.

	  For `stanza_declaration_shapes`, build A separates deconstructions from ordinary declarations.
	  The `merge` variant lets a deconstruction written entirely with `var` join other `var` declarations under both ZA0002 and ZA0003.

	- Each build gets a generated global analyzer config and its own error log in SARIF 2.1 through two MSBuild files,
	  so no file of the codebase changes. The level is the package's own StanzaLevel property.

	  The survey sets GeneratePackageOnBuild to false and stops if a project overrides that value to enable packing.
	  CustomBeforeMicrosoftCommonProps sets the intermediate and final output paths in the temporary directory.
	  The survey checks directories and compiler outputs such as XML documentation before compiling.
	  A path outside the temporary directory stops the build. Custom targets can still write other files.
	  Restore can still write to the project's obj directory.
	  CustomAfterDirectoryBuildTargets imports the survey targets after Directory.Build.targets.

	- The package's own survey report, ZA1103, names each file the analyzers read when `stanza_survey = true` is set,
	  and adds `followed` counts and receivers. Each build sets the key and turns ZA1103 on at suggestion,
	  which outranks a bulk severity line of the .editorconfig of the codebase.

	  The counts come from build A only, because the report skips a gap that a rule which is on already owns, so build B would count a gap twice.

	  The files come from build A too, and the run stops when build B names other files in the solution directory.
	  A file each build compiles from its own intermediate directory lies outside it, so no build is compared on it.
	  A package without that report names no file, so the run stops before it writes anything.

	- A line of the .editorconfig of the codebase wins over the generated config.
	  The error logs say which rules the compiler found off, for a whole project or for part of its code, through configuration or NoWarn.

	  A rule that is off reports nothing whatever the code does, which would read as code that follows its partner.
	  The survey leaves such a rule out, and its partner, and says which project did it.
	  A #pragma or a SuppressMessage hides single findings, which the logs still hold and count, so it leaves the rule in.

	- The file and line counts measure the files the report names in the solution directory and no others,
	  so they cover the code the findings and the followed counts come from.

	  The report sits at the start of each file, ahead of any #line directive, so it names the file itself.
	  A file with a #line hidden directive keeps no report in the log, so the counts leave it out.
	  The run stops when a file address is invalid, a named file is missing or the report names no file there.

	  Roslyn runs no analyzer on a file it treats as generated, by its name, its header or `generated_code = true`,
	  and the report skips a file that names GeneratedCode or CompilerGenerated, so none of them counts.
	  A file that no project compiles counts neither, and a finding outside the files counted is left out.

	  A file where the configuration of the codebase turns ZA1103 or the key off is read but not named, so it counts neither,
	  and the run warns and names its project.

	- The survey and the check pass their own targets file through CustomAfterDirectoryBuildTargets, which holds one file and chains nothing.
	  Each mode checks the projects the solution lists or the project passed directly. This check does not follow project references.
	  With neither argument, the check looks in the current directory for solutions, then for projects if it finds no solution.
	  If a project tested sets that property, even for one target framework, the run stops because its file or the survey's would be skipped.

	- The temporary files are removed whether the run succeeds or fails.

	Check (`-Check -Proposal <file>`) makes a git worktree of HEAD in a temporary directory, so the files of the working tree stay as they are.
	There it runs `stanza-format --all` at level `none` and commits the result as the baseline,
	puts the proposal in place and runs `stanza-format --all` again, and commits that.

	The proposal is appended to the .editorconfig of the directory the check runs from, which a file there keeps,
	or becomes that file when none exists. An appended section wins over the same key above it, so the proposal reads
	as a team would merge it, and the indentation and charset settings of the codebase still apply.
	The check displays `git diff --shortstat` and counts files and lines from `--numstat`. Both omit the .editorconfig the proposal changed.

	The check uses a detached worktree, skips Git hooks and reports the worktree path if Git cannot remove it afterwards.
	It refuses outside a git repository, when the current directory is absent from HEAD,
	or when a source, project or settings file has uncommitted changes, including a rename to or from such a file.

.PARAMETER Solution
	The solution file or project to survey, as `dotnet build` takes it. Optional with -Check, where it names the solution stanza-format runs on.

.PARAMETER Check
	Checks a proposal instead of surveying.

.PARAMETER Proposal
	The .editorconfig a proposal holds, such as stanza-proposal.editorconfig.

.PARAMETER Level
	The level the proposal run uses, one of the values of the StanzaLevel property of the package: minimal, recommended, stanza or none.
	Without it the run keeps the level the projects set, or the package default, recommended.

.PARAMETER Formatter
	The formatter the proposal run uses, one of the values of the StanzaFormatter property of the package: stanza-format or csharpier.
	Without it the run keeps the formatter the projects set, or the package's stanza-format.

.PARAMETER StanzaFormat
	The command that runs stanza-format, as a command followed by its leading arguments, separated by commas. The default is `stanza-format` on the path,
	then the nearest tool manifest that lists it, from the run directory up to the worktree root or a manifest with isRoot set to true.

.EXAMPLE
	./survey.ps1 -Solution MyApp.slnx

.EXAMPLE
	./survey.ps1 -Check -Proposal stanza-proposal.editorconfig
#>
[CmdletBinding(DefaultParameterSetName = 'Survey')]
param(
	[Parameter(ParameterSetName = 'Survey', Mandatory = $true)]
	[Parameter(ParameterSetName = 'Check')]
	[string] $Solution,

	[Parameter(ParameterSetName = 'Check', Mandatory = $true)]
	[switch] $Check,

	[Parameter(ParameterSetName = 'Check', Mandatory = $true)]
	[string] $Proposal,

	[Parameter(ParameterSetName = 'Check')]
	[string[]] $StanzaFormat,

	[Parameter(ParameterSetName = 'Check')]
	[ValidateSet('minimal', 'recommended', 'stanza', 'none')]
	[string] $Level,

	[Parameter(ParameterSetName = 'Check')]
	[ValidateSet('stanza-format', 'csharpier')]
	[string] $Formatter
)

# The error preference stays Continue: each exit code is checked below,
# and under Stop, Windows PowerShell would end the run at a line a tool writes to a redirected error stream.
Set-StrictMode -Version Latest

# The pairs of the analyzer, first half then second half, in the order of the table in docs/csharp/Which-rule-owns-which-gap.md.
# That table also lists the markup pairs, which the analyzer's levels do not hold, so they are not here.
# .github/scripts/Test-SurveyScript.ps1 checks this table against that page, so a pair added there fails it until it is added here.
$pairTable = @'
ZA0101 ZA0102
ZA0111 ZA0112
ZA0121 ZA0122
ZA0131 ZA0132
ZA0141 ZA0142
ZA0151 ZA0152
ZA0161 ZA0162
ZA0171 ZA0172
ZA0201 ZA0202
ZA0306 ZA0307
ZA0907 ZA0908
ZA0196 ZA0197
ZA0198 ZA0199
ZA0651 ZA0652
ZA0702 ZA0703
'@

# The settings that pick a variant, one to a line: the key, its values with the default first, and the rules whose findings the values change.
# Mark a key alone if other settings can change which gaps its rules judge.
# No rule here is half of a pair, because a build that enabled a half beside the other builds would count it twice.
# .github/scripts/Test-SurveyScript.ps1 and a Repository guard of the analyzer tests check this table against the option pages: the default, the values and the rules.
$variantTable = @'
stanza_commented_sibling_scope all,blocks ZA0016,ZA0103,ZA0113,ZA0123,ZA0133,ZA0143,ZA0153,ZA0163,ZA0173
stanza_declaration_shapes split,merge ZA0002,ZA0003,ZA0052,ZA0055
stanza_multi_line_member_part either,body,signature,both ZA0301,ZA0302,ZA0303,ZA0304,ZA0305
stanza_base_call_gaps both,opening,closing ZA0014
stanza_return_gaps multiline,multiline_or_unrelated,unrelated ZA0013 alone
stanza_region_padding padded,tight ZA0401,ZA0404
stanza_conditional_block_padding tight,padded ZA0402,ZA0404
stanza_suppression_block_padding tight,padded ZA0403,ZA0404
'@

# The version of stanza-survey.json. Version 2 adds the counts of each setting that picks a variant, and the counts of its rules under each value; the site still reads version 1.
$surveyFormat = 2
$bucketSize = 10
$reportId = 'ZA1103'
$bucketCount = 20
$defaultIndentSize = 4

$caseInsensitivePaths = [System.IO.Path]::DirectorySeparatorChar -eq '\'
$utf8 = New-Object System.Text.UTF8Encoding($false)

function Get-Property {
	param($Object, [string] $Name)

	if ($null -eq $Object) {
		return $null
	}

	$property = $Object.PSObject.Properties[$Name]

	if ($null -eq $property) {
		return $null
	}

	return $property.Value
}

# Returns a path in the form the file set and the error logs share: full, and in lower case where the file system ignores case.
# An 8.3 short name and the long name of one file give one key.
function ConvertTo-PathKey {
	param([string] $Path)

	$full = ConvertTo-LongPath ([System.IO.Path]::GetFullPath($Path))

	if ($caseInsensitivePaths) {
		return $full.ToLowerInvariant()
	}

	return $full
}

$longPaths = @{}

# Returns a full path with each 8.3 short name in it spelled long, as a search for a short name returns the entry under its long name.
# Only a name with a tilde can be short, so any other path costs nothing, and each directory is looked up once.
function ConvertTo-LongPath {
	param([string] $Path)

	if (-not $caseInsensitivePaths -or $Path.IndexOf('~') -lt 0) {
		return $Path
	}

	$root = [System.IO.Path]::GetPathRoot($Path)
	$long = $root

	foreach ($part in $Path.Substring($root.Length).Split([char[]] @([char] 92, '/'), [System.StringSplitOptions]::RemoveEmptyEntries)) {
		$next = [System.IO.Path]::Combine($long, $part)

		if ($part.IndexOf('~') -ge 0) {
			if (-not $longPaths.ContainsKey($next)) {
				$found = @(if ([System.IO.Directory]::Exists($long)) { [System.IO.Directory]::GetFileSystemEntries($long, $part) })
				$longPaths[$next] = if ($found.Count -eq 1) { $found[0] } else { $next }
			}

			$next = $longPaths[$next]
		}

		$long = $next
	}

	return $long
}

# Returns the key prefix that every path inside a directory starts with.
function Get-InsidePrefix {
	param([string] $Directory)

	return (ConvertTo-PathKey $Directory).TrimEnd([char] 92, '/') + [System.IO.Path]::DirectorySeparatorChar
}

function Remove-Directory {
	param([string] $Path)

	for ($attempt = 0; $attempt -lt 5; $attempt++) {
		if (-not (Test-Path -LiteralPath $Path)) {
			return
		}

		try {
			Remove-Item -LiteralPath $Path -Recurse -Force -ErrorAction Stop
		}
		catch {
			Start-Sleep -Milliseconds 400
		}
	}

	if (Test-Path -LiteralPath $Path) {
		Write-Host "Could not remove the temporary directory $Path." -ForegroundColor Yellow
	}
}

function New-TemporaryDirectory {
	param([string] $Prefix)

	$path = Join-Path ([System.IO.Path]::GetTempPath()) ($Prefix + [guid]::NewGuid().ToString('N'))
	$null = New-Item -ItemType Directory -Path $path

	return $path
}

function ConvertTo-JsonString {
	param([string] $Text)

	$builder = New-Object System.Text.StringBuilder
	$null = $builder.Append('"')

	foreach ($character in $Text.ToCharArray()) {
		if ($character -ceq '"') {
			$null = $builder.Append('\"')
		}
		elseif ($character -ceq '\') {
			$null = $builder.Append('\\')
		}
		elseif ([int] $character -lt 32) {
			$null = $builder.Append('\u' + ([int] $character).ToString('x4'))
		}
		else {
			$null = $builder.Append($character)
		}
	}

	$null = $builder.Append('"')

	return $builder.ToString()
}

# ---------------------------------------------------------------------------------------------------------------------
# Survey
# ---------------------------------------------------------------------------------------------------------------------

# Returns the indent size the .editorconfig of the solution directory, or one above it, sets for C# files; a tab counts as that many columns.
function Get-IndentSize {
	param([string] $Directory)

	$current = $Directory

	while ($current) {
		$path = Join-Path $current '.editorconfig'

		if (Test-Path -LiteralPath $path -PathType Leaf) {
			$applies = $false
			$root = $false
			$indent = $null
			$tabWidth = $null

			foreach ($line in [System.IO.File]::ReadAllLines($path)) {
				$text = $line.Trim()

				if ($text.Length -eq 0 -or $text.StartsWith('#') -or $text.StartsWith(';')) {
					continue
				}

				if ($text -match '^\[(.+)\]$') {
					$applies = $Matches[1] -match '^(\*\*/)?\*{1,2}(\.cs|\.\{([^}]*,)?cs(,[^}]*)?\})?$'

					continue
				}

				if ($text -match '^([A-Za-z0-9_.\-]+)\s*[=:]\s*(.*)$') {
					$key = $Matches[1].ToLowerInvariant()
					$value = $Matches[2].Trim().ToLowerInvariant()

					if ($key -eq 'root' -and -not $applies) {
						$root = $value -eq 'true'
					}
					elseif ($applies -and $key -eq 'indent_size') {
						$indent = $value
					}
					elseif ($applies -and $key -eq 'tab_width') {
						$tabWidth = $value
					}
				}
			}

			if ($null -ne $indent) {
				if ($indent -match '^\d+$' -and [int] $indent -gt 0) {
					return [int] $indent
				}

				if ($indent -eq 'tab' -and $null -ne $tabWidth -and $tabWidth -match '^\d+$' -and [int] $tabWidth -gt 0) {
					return [int] $tabWidth
				}

				return $defaultIndentSize
			}

			if ($root) {
				return $defaultIndentSize
			}
		}

		$parent = [System.IO.Directory]::GetParent($current)
		$current = if ($null -eq $parent) { $null } else { $parent.FullName }
	}

	return $defaultIndentSize
}

# Measures the files the analyzers read that lie in the solution directory: their lines and the length of every line, reading each file itself.
# The set holds each path once, so a file that several projects or target frameworks compile counts once.
function Measure-Source {
	param(
		[string] $Directory,

		$Files
	)

	$indentSize = Get-IndentSize $Directory
	$counts = New-Object 'int[]' $bucketCount
	$over = 0
	$lines = 0
	$set = New-Object 'System.Collections.Generic.HashSet[string]'
	$extraPerTab = $indentSize - 1
	$inside = Get-InsidePrefix $Directory

	foreach ($path in $Files) {
		if (-not $path.StartsWith($inside, [System.StringComparison]::Ordinal)) {
			continue
		}

		if (-not [System.IO.File]::Exists($path)) {
			throw "The survey report ZA1103 names $path as read, but no such file exists, so its lines can't be counted, and nothing was written."
		}

		$content = [System.IO.File]::ReadAllLines($path)

		$null = $set.Add($path)
		$lines += $content.Length

		foreach ($line in $content) {
			$length = $line.Length

			if ($extraPerTab -ne 0 -and $line.IndexOf("`t") -ge 0) {
				$length += ($line.Length - $line.Replace("`t", '').Length) * $extraPerTab
			}

			$bucket = [int][System.Math]::Floor($length / $bucketSize)

			if ($bucket -ge $bucketCount) {
				$over++
			}
			else {
				$counts[$bucket]++
			}
		}
	}

	return [pscustomobject]@{
		Files = $set.Count
		Lines = $lines
		Counts = $counts
		Over = $over
		Set = $set
	}
}

function Get-PairList {
	$pairs = New-Object System.Collections.Generic.List[object]

	foreach ($row in ($pairTable -split "\r?\n")) {
		if ($row -match '^(ZA\d{4}) (ZA\d{4})$') {
			$pairs.Add([pscustomobject]@{ First = $Matches[1]; Second = $Matches[2] })
		}
	}

	return $pairs
}

function Get-VariantList {
	$variants = New-Object System.Collections.Generic.List[object]

	foreach ($row in ($variantTable -split "\r?\n")) {
		if ($row -match '^(stanza_[a-z_]+) ([a-z_-]+(?:,[a-z_-]+)+) (ZA\d{4}(?:,ZA\d{4})*)(?<alone> alone)?$') {
			$variants.Add([pscustomobject]@{
				Key = $Matches[1]
				Values = @($Matches[2] -split ',')
				Rules = @($Matches[3] -split ',')
				Alone = $Matches.ContainsKey('alone')
			})
		}
	}

	return $variants
}

# Each build holds the position of the value each of its keys takes. A shared rule or a key marked alone needs a separate build.
function Get-VariantBuild {
	param($Variants)

	$builds = New-Object System.Collections.Generic.List[object]

	foreach ($variant in $Variants) {
		for ($position = 1; $position -lt $variant.Values.Count; $position++) {
			$chosen = $null

			foreach ($build in $builds) {
				if ($variant.Alone -or $build.Alone) {
					continue
				}

				if (-not @($variant.Rules | Where-Object { $build.Rules.Contains($_) })) {
					$chosen = $build

					break
				}
			}

			if ($null -eq $chosen) {
				$chosen = [pscustomobject]@{ Positions = [ordered]@{}; Rules = New-Object 'System.Collections.Generic.HashSet[string]'; Alone = $variant.Alone }
				$builds.Add($chosen)
			}

			$chosen.Positions[$variant.Key] = $position
			$chosen.Rules.UnionWith([string[]] $variant.Rules)
		}
	}

	return $builds
}

# Writes the two MSBuild files one survey build imports and returns their paths.
# The first sets the output paths early. Its initial targets check packing and output paths after project and SDK evaluation.
# The second adds the generated global config, from the rules of the package's none level, once the package has chosen its level files,
# and sends the error log of each project and target framework to its own file.
function New-BuildFile {
	param(
		[string] $Directory,
		[string] $Build,
		[string[]] $Enabled,
		[bool] $WithSingles,
		[string[]] $PairIds,
		[string[]] $KeyLines = @()
	)

	$null = New-Item -ItemType Directory -Path (Join-Path $Directory 'sarif'), (Join-Path $Directory 'config'), (Join-Path $Directory 'report')

	$props = @'
<Project InitialTargets="_StanzaCheckPacking;_StanzaCheckOutput">
	<PropertyGroup>
		<_StanzaSurveyKey>$(MSBuildProjectName)-$([MSBuild]::StableStringHash('$(MSBuildProjectFullPath)'))</_StanzaSurveyKey>
		<IntermediateOutputPath>$(MSBuildThisFileDirectory)obj\$(_StanzaSurveyKey)\$(TargetFramework)\</IntermediateOutputPath>
		<OutputPath>$(MSBuildThisFileDirectory)bin\$(_StanzaSurveyKey)\$(TargetFramework)\</OutputPath>
	</PropertyGroup>

	<!-- NuGet packs in the outer build, where the checks on compiler output paths do not run. -->
	<Target Name="_StanzaCheckPacking">
		<Error Condition="'$(GeneratePackageOnBuild)' == 'true'"
		       Text="The project overrides GeneratePackageOnBuild to enable packing. Disable automatic packing before running the survey." />
	</Target>

	<Target Name="_StanzaCheckOutput" Condition="'$(IsCrossTargetingBuild)' != 'true'">
		<ItemGroup>
			<_StanzaOutput Include="$(OutputPath);$(IntermediateOutputPath);$(OutDir);$(TargetPath);$(TargetRefPath)" />
			<_StanzaOutput Include="@(DocFileItem);@(IntermediateAssembly);@(IntermediateRefAssembly);$(PdbFile);$(ErrorLog)" />
			<_StanzaOutput Include="$(CompilerGeneratedFilesOutputPath);$(GeneratedAssemblyInfoFile);$(GeneratedGlobalUsingsFile);$(GeneratedMSBuildEditorConfigFile)" />
			<_StanzaOutput Include="$(ProjectDepsFilePath);$(ProjectRuntimeConfigFilePath);$(ProjectRuntimeConfigDevFilePath)" />
		</ItemGroup>
		<Error Condition="!$([System.String]::Copy('%(_StanzaOutput.FullPath)').StartsWith('$(MSBuildThisFileDirectory)', System.StringComparison.Ordinal))"
		       Text="The project directs build output outside the survey directory to %(_StanzaOutput.FullPath). Remove the project's override of this output path." />
	</Target>
</Project>
'@

	$singles = if ($WithSingles) { '<_StanzaSurveyOn Include="@(_StanzaSurveyKnown)" Exclude="@(_StanzaSurveyPair)" />' } else { '' }

	$targets = @'
<Project>
	<PropertyGroup>
		<_StanzaSurveyKey>$(MSBuildProjectName)~$([MSBuild]::StableStringHash('$(MSBuildProjectFullPath)'))~$(TargetFramework)</_StanzaSurveyKey>
		<ErrorLog>$(MSBuildThisFileDirectory)sarif\$(_StanzaSurveyKey).sarif,version=2.1</ErrorLog>
	</PropertyGroup>

	<Target Name="_StanzaSurveyConfig" AfterTargets="_StanzaAddLevel" BeforeTargets="CoreCompile">
		<ReadLinesFromFile File="$(_StanzaPresetDirectory)none.globalconfig">
			<Output TaskParameter="Lines" ItemName="_StanzaSurveyNoneLine" />
		</ReadLinesFromFile>

		<PropertyGroup>
			<_StanzaSurveyVersion>$([System.Text.RegularExpressions.Regex]::Match('$(_StanzaPresetDirectory)', '[^\\/]+(?=[\\/]build[\\/]presets[\\/]?$)').Value)</_StanzaSurveyVersion>
		</PropertyGroup>

		<ItemGroup>
			<_StanzaSurveyKnown Include="$([System.Text.RegularExpressions.Regex]::Match('%(_StanzaSurveyNoneLine.Identity)', '^dotnet_diagnostic\.(ZA\d{4})\.severity').Groups[1].Value)" />
			<_StanzaSurveyPair Include="@@PAIRS@@" />
			<_StanzaSurveyOn Include="@@HALVES@@" />
			@@SINGLES@@
			<_StanzaSurveyLine Include="is_global = true" />
			<_StanzaSurveyLine Include="global_level = -50" />
			<_StanzaSurveyLine Include="stanza_survey = true" />
			@@KEYS@@
			<_StanzaSurveyLine Include="dotnet_diagnostic.ZA1103.severity = suggestion" />
			<_StanzaSurveyLine Include="dotnet_diagnostic.ZA1101.severity = none" />
			<_StanzaSurveyLine Include="dotnet_diagnostic.ZA1102.severity = none" />
			<_StanzaSurveyLine Include="@(_StanzaSurveyOn->'dotnet_diagnostic.%(Identity).severity = suggestion')" />
		</ItemGroup>

		<WriteLinesToFile File="$(MSBuildThisFileDirectory)config\$(_StanzaSurveyKey).globalconfig" Lines="@(_StanzaSurveyLine)" Overwrite="true" />
		<WriteLinesToFile File="$(MSBuildThisFileDirectory)report\rules-$(_StanzaSurveyKey).txt" Lines="@(_StanzaSurveyOn)" Overwrite="true" />
		<WriteLinesToFile File="$(MSBuildThisFileDirectory)report\version-$(_StanzaSurveyKey).txt" Lines="$(_StanzaSurveyVersion)" Overwrite="true" />

		<ItemGroup>
			<EditorConfigFiles Include="$(MSBuildThisFileDirectory)config\$(_StanzaSurveyKey).globalconfig" />
		</ItemGroup>
	</Target>
</Project>
'@

	$keys = ($KeyLines | ForEach-Object { "<_StanzaSurveyLine Include=`"$_`" />" }) -join "`n`t`t`t"

	$targets = $targets.Replace('@@PAIRS@@', ($PairIds -join ';')).Replace('@@HALVES@@', ($Enabled -join ';')).Replace('@@SINGLES@@', $singles).Replace('@@KEYS@@', $keys)

	$propsPath = Join-Path $Directory 'survey.props'
	$targetsPath = Join-Path $Directory 'survey.targets'

	[System.IO.File]::WriteAllText($propsPath, $props, $utf8)
	[System.IO.File]::WriteAllText($targetsPath, $targets, $utf8)

	return [pscustomobject]@{ Props = $propsPath; Targets = $targetsPath }
}

# Lists the project files a solution or project names, or the ones of a directory that has no solution file.
function Get-ProjectFile {
	param([string] $Path)

	if (Test-Path -LiteralPath $Path -PathType Container) {
		$solutions = @(Get-ChildItem -LiteralPath $Path -File | Where-Object { $_.Extension -in '.sln', '.slnx' } | ForEach-Object { $_.FullName })

		if ($solutions.Count -eq 0) {
			return @(Get-ChildItem -LiteralPath $Path -File | Where-Object { $_.Extension -match '^\.[a-z]+proj$' } | ForEach-Object { $_.FullName })
		}

		return @($solutions | ForEach-Object { Get-ProjectFile $_ } | Select-Object -Unique)
	}

	if ($Path -notmatch '(?i)\.slnx?$') {
		return @($Path)
	}

	$listed = @(& dotnet sln $Path list)

	if ($LASTEXITCODE -ne 0) {
		throw "dotnet sln could not list the projects of $Path.`n$($listed -join "`n")"
	}

	$base = [System.IO.Path]::GetDirectoryName($Path)

	# The first two lines are the heading and its rule.
	return @($listed | Select-Object -Skip 2 | Where-Object { $_.Trim() } | ForEach-Object { [System.IO.Path]::GetFullPath((Join-Path $base $_.Trim())) })
}

# Both modes hand their own targets file to MSBuild through CustomAfterDirectoryBuildTargets, which holds one value and chains nothing.
# A project that sets the property itself would have its file skipped, or the survey's level and formatter skipped, without a word,
# so the run checks the outer project and every inner build before it changes anything.
function Assert-NoChainedTargets {
	param([string[]] $Project, [string] $Framework, [string[]] $BuildProperties = @())

	foreach ($file in $Project) {
		$arguments = @('msbuild', $file, '-nologo', '-getProperty:CustomAfterDirectoryBuildTargets,TargetFrameworks') + $BuildProperties

		if ($Framework) {
			$arguments += "-p:TargetFramework=$Framework"
		}

		$output = @(& dotnet @arguments)

		if ($LASTEXITCODE -ne 0) {
			throw "MSBuild could not evaluate $file for CustomAfterDirectoryBuildTargets.`n$($output -join "`n")"
		}

		$properties = (($output -join "`n") | ConvertFrom-Json -ErrorAction Stop).Properties
		$text = $properties.CustomAfterDirectoryBuildTargets.Trim()

		if ($text) {
			throw "$file sets CustomAfterDirectoryBuildTargets (to $text). The survey passes its own file through that property, which holds one file and does not chain, so it can't run on this codebase yet. Nothing was changed."
		}

		if (-not $Framework) {
			foreach ($target in $properties.TargetFrameworks.Split(';')) {
				if ($target.Trim()) {
					Assert-NoChainedTargets -Project $file -Framework $target.Trim() -BuildProperties $BuildProperties
				}
			}
		}
	}
}

# Evaluate the project with the same global properties as the build, except for the targets import under test.
function Get-SurveyBuildProperty {
	param([string] $Props)

	return @(
		'-p:StanzaLevel=none',
		"-p:CustomBeforeMicrosoftCommonProps=$Props",
		'-p:GeneratePackageOnBuild=false',
		'-p:TreatWarningsAsErrors=false',
		'-p:RunAnalyzers=true',
		'-p:RunAnalyzersDuringBuild=true',
		'-p:UseSharedCompilation=false'
	)
}

function Invoke-SurveyBuild {
	param(
		[string] $SolutionPath,
		[string] $Name,
		$Files
	)

	$arguments = @(
		'build', $SolutionPath, '-nologo', '-verbosity:quiet', '-nodeReuse:false',
		"-p:CustomAfterDirectoryBuildTargets=$($Files.Targets)"
	) + (Get-SurveyBuildProperty $Files.Props)

	$output = @(& dotnet @arguments)

	if ($LASTEXITCODE -ne 0) {
		$errors = @($output | Where-Object { $_ -match '\berror\b' } | Select-Object -Unique -First 15)
		$shown = if ($errors.Count -gt 0) { $errors } else { @($output | Select-Object -Last 15) }

		$message = "Build $Name of $SolutionPath failed with exit code $LASTEXITCODE, so there is nothing to count."

		if ($output -cmatch "'Default'.*Microsoft\.CodeAnalysis\.ReportDiagnostic" -and $output -cmatch 'SarifV2ErrorLogger\.WriteInvocations') {
			$message += "`nThe SDK compiler failed to write SARIF 2.1. Check .editorconfig for a diagnostic with .severity = default. Try an explicit severity that matches your intent, or run the survey with a different SDK."
		}

		throw ($message + "`n" + ($shown -join "`n"))
	}
}

function Add-ProjectEntry {
	param($Table, [string] $Id, [string] $Project)

	if (-not $Table.ContainsKey($Id)) {
		$Table[$Id] = New-Object 'System.Collections.Generic.SortedSet[string]' ([System.StringComparer]::Ordinal)
	}

	$null = $Table[$Id].Add($Project)
}

# Adds the files, counts and findings of one error log to the state of its build, for every file it names.
function Read-ErrorLog {
	param(
		[string] $Path,
		$State,
		[string] $Project
	)

	$log = [System.IO.File]::ReadAllText($Path) | ConvertFrom-Json

	foreach ($run in @(Get-Property $log 'runs')) {
		foreach ($rule in @(Get-Property (Get-Property (Get-Property $run 'tool') 'driver') 'rules')) {
			$id = Get-Property $rule 'id'

			if ($id) {
				$null = $State.Known.Add([string] $id)

				# A rule the build turned on that configuration or NoWarn suppressed somewhere is off for part of the code,
				# so its findings are missing there while its partner's are not. A #pragma or a SuppressMessage hides single findings,
				# which the log still holds with an inSource suppression and counts, so the rule stays in.
				# The compiler writes isEverSuppressed as the string "true", and the kinds as a list.
				$properties = Get-Property $rule 'properties'
				$ever = [string] (Get-Property $properties 'isEverSuppressed')
				$kinds = @(Get-Property $properties 'suppressionKinds' | ForEach-Object { [string] $_ })

				if ($State.Enabled.Contains([string] $id) -and $ever -ieq 'true' -and ($kinds -contains 'external')) {
					Add-ProjectEntry $State.Partial ([string] $id) $Project
				}

				# The survey report off for part of the code names none of the files there, so they drop out of the counts.
				if ([string] $id -ceq $reportId -and $ever -ieq 'true' -and ($kinds -contains 'external')) {
					$null = $State.ReportOff.Add($Project)
				}
			}
		}

		# A rule the build turned on that the compiler configured as disabled is off for the whole compilation.
		foreach ($invocation in @(Get-Property $run 'invocations')) {
			foreach ($override in @(Get-Property $invocation 'ruleConfigurationOverrides')) {
				$id = [string] (Get-Property (Get-Property $override 'descriptor') 'id')

				if ($id -and $State.Enabled.Contains($id) -and (Get-Property (Get-Property $override 'configuration') 'enabled') -eq $false) {
					Add-ProjectEntry $State.Off $id $Project
				}

				if ($id -ceq $reportId -and (Get-Property (Get-Property $override 'configuration') 'enabled') -eq $false) {
					$null = $State.ReportOff.Add($Project)
				}
			}
		}

		foreach ($result in @(Get-Property $run 'results')) {
			$text = [string] (Get-Property (Get-Property $result 'message') 'text')
			$location = @(Get-Property $result 'locations') | Select-Object -First 1
			$physical = Get-Property $location 'physicalLocation'
			$uri = [string] (Get-Property (Get-Property $physical 'artifactLocation') 'uri')
			$region = Get-Property $physical 'region'
			$survey = $text -cmatch '^stanza_survey (followed|receiver) (.+) (\d+)$'
			$kind = if ($survey) { $Matches[1] } else { $null }
			$subject = if ($survey) { $Matches[2] } else { $null }
			$count = if ($survey) { [long] $Matches[3] } else { 0 }
			$fileKey = $null

			if ($uri) {
				try {
					$address = [System.Uri] $uri

					if ($address.IsFile) {
						$fileKey = ConvertTo-PathKey $address.LocalPath
					}
				}
				catch {
					$fileKey = $null
				}
			}

			# A file the report names is one the analyzers read, whichever way the error log spells its address.
			if ($text -ceq 'stanza_survey file') {
				if (-not $fileKey) {
					throw "The survey report in $Path names a file without a usable file URI ('$uri')."
				}

				$null = $State.Files.Add($fileKey)

				continue
			}

			# A file whose own config turns off the key the survey turns on is read but not named.
			if ($text -ceq 'stanza_survey off') {
				if ($null -ne $fileKey) {
					Add-ProjectEntry $State.KeyOff $Project $fileKey
				}

				continue
			}

			if ($survey) {
				if ($null -eq $fileKey -or -not $State.Counts) {
					continue
				}

				$key = "$fileKey|$subject"

				if ($kind -eq 'followed') {
					if (-not $State.Followed.ContainsKey($key) -or $State.Followed[$key] -lt $count) {
						$State.Followed[$key] = $count
					}
				}
				elseif (-not $State.Receivers.ContainsKey($key) -or $State.Receivers[$key] -lt $count) {
					$State.Receivers[$key] = $count
				}

				continue
			}

			$id = [string] (Get-Property $result 'ruleId')

			if (-not $State.Enabled.Contains($id)) {
				continue
			}

			$place = "$id|$fileKey|$(Get-Property $region 'startLine')|$(Get-Property $region 'startColumn')|$(Get-Property $region 'endLine')|$(Get-Property $region 'endColumn')|$text"
			$State.Results.Add([pscustomobject]@{ Id = $id; File = $fileKey; Place = $place })
		}
	}
}

# Reads the error logs of one build. The counts of a build that passes -Counts $false are dropped, and the findings and counts wait
# for Complete-SurveyState, because the files the survey counts are known only once every build has named the files its analyzers read.
# The places of the rules in -Tracked are kept apart, so that the values of a variant key can be compared place by place.
function Get-SurveyState {
	param(
		[string] $Directory,

		$Counted = $null,

		[string] $Name = '',

		[bool] $Counts = $true,

		$Tracked = $null
	)

	$state = [pscustomobject]@{
		Name = $Name
		Counts = $Counts
		Tracked = if ($null -eq $Tracked) { New-Object 'System.Collections.Generic.HashSet[string]' } else { $Tracked }
		Places = @{}
		Enabled = New-Object 'System.Collections.Generic.HashSet[string]'
		Known = New-Object 'System.Collections.Generic.HashSet[string]'
		Files = New-Object 'System.Collections.Generic.HashSet[string]'
		ReportOff = New-Object 'System.Collections.Generic.SortedSet[string]' ([System.StringComparer]::Ordinal)
		KeyOff = @{}
		Results = New-Object 'System.Collections.Generic.List[object]'
		Seen = New-Object 'System.Collections.Generic.HashSet[string]'
		Off = @{}
		Partial = @{}
		Findings = @{}
		Followed = [hashtable]::new([System.StringComparer]::Ordinal)
		Receivers = [hashtable]::new([System.StringComparer]::Ordinal)
		Outside = 0
		Version = $null
	}

	foreach ($file in (Get-ChildItem -LiteralPath (Join-Path $Directory 'report') -Filter 'rules-*.txt')) {
		foreach ($id in [System.IO.File]::ReadAllLines($file.FullName)) {
			if ($id.Trim()) {
				$null = $state.Enabled.Add($id.Trim())
			}
		}
	}

	foreach ($id in $state.Enabled) {
		$state.Findings[$id] = 0
	}

	foreach ($file in (Get-ChildItem -LiteralPath (Join-Path $Directory 'report') -Filter 'version-*.txt')) {
		$version = ([System.IO.File]::ReadAllText($file.FullName)).Trim()

		if ($version) {
			$state.Version = $version
		}
	}

	foreach ($file in (Get-ChildItem -LiteralPath (Join-Path $Directory 'sarif') -Filter '*.sarif')) {
		# The name of the log is the project, a hash of its path and the target framework, apart by tildes.
		$parts = @($file.BaseName -split '~')
		$project = if ($parts.Count -ge 3) { ($parts[0..($parts.Count - 3)] -join '~') + $(if ($parts[-1]) { " ($($parts[-1]))" } else { '' }) } else { $file.BaseName }

		Read-ErrorLog -Path $file.FullName -State $state -Project $project
	}

	if ($null -ne $Counted) {
		Complete-SurveyState -State $state -Counted $Counted
	}

	return $state
}

# Counts the findings of the files the survey counts, once each, and every other finding as outside, once for each log that holds it.
# The followed counts and receivers of the other files are dropped.
function Complete-SurveyState {
	param($State, $Counted)

	foreach ($result in $State.Results) {
		if ($null -eq $result.File -or -not $Counted.Contains($result.File)) {
			$State.Outside++

			continue
		}

		if ($State.Seen.Add($result.Place)) {
			$State.Findings[$result.Id] = 1 + $State.Findings[$result.Id]

			if ($State.Tracked.Contains($result.Id)) {
				if (-not $State.Places.ContainsKey($result.Id)) {
					$State.Places[$result.Id] = New-Object 'System.Collections.Generic.HashSet[string]'
				}

				$null = $State.Places[$result.Id].Add($result.Place)
			}
		}
	}

	# A key is the file and then the rule or the receiver, whose name holds no vertical bar.
	foreach ($table in @($State.Followed, $State.Receivers)) {
		foreach ($key in @($table.Keys)) {
			if (-not $Counted.Contains($key.Substring(0, $key.LastIndexOf('|')))) {
				$table.Remove($key)
			}
		}
	}
}

# Returns a warning for each project where the survey report is off for some files, which drop out of every count without a finding to show it.
function Get-ReportGapWarning {
	param($States)

	$off = New-Object 'System.Collections.Generic.SortedSet[string]' ([System.StringComparer]::Ordinal)
	$keyOff = @{}

	foreach ($state in $States) {
		foreach ($project in $state.ReportOff) {
			$null = $off.Add($project)
		}

		foreach ($entry in $state.KeyOff.GetEnumerator()) {
			foreach ($file in $entry.Value) {
				Add-ProjectEntry $keyOff $entry.Key $file
			}
		}
	}

	$warnings = New-Object System.Collections.Generic.List[string]

	foreach ($project in $off) {
		$warnings.Add("$project turns off $reportId, the survey report, in at least part of the code, so the survey leaves out the files there.")
	}

	foreach ($project in @($keyOff.Keys | Sort-Object { $_ } -CaseSensitive)) {
		$count = $keyOff[$project].Count
		$which = if ($count -eq 1) { '1 file, so the survey leaves it out' } else { "$count files, so the survey leaves them out" }
		$warnings.Add("$project turns off stanza_survey for $which.")
	}

	# The comma keeps the list whole, which PowerShell would otherwise unroll.
	return ,$warnings
}

# Returns the files inside the solution directory that the analyzers read, as the survey report of the first build names them.
# Every build compiles the same projects with the same marks of generated code, so a build that names other files there stops the run.
# Each build writes its intermediate files to a directory of its own, so a file compiled from there is compared nowhere.
function Get-ReadFile {
	param($States, [string] $Directory)

	$inside = Get-InsidePrefix $Directory
	$sets = @()

	foreach ($state in $States) {
		$set = New-Object 'System.Collections.Generic.HashSet[string]'

		foreach ($path in $state.Files) {
			if ($path.StartsWith($inside, [System.StringComparison]::Ordinal)) {
				$null = $set.Add($path)
			}
		}

		$sets += , $set
	}

	$trusted = $sets[0]

	for ($index = 1; $index -lt $sets.Count; $index++) {
		$other = $sets[$index]

		if ($trusted.SetEquals($other)) {
			continue
		}

		$differ = @(@($trusted | Where-Object { -not $other.Contains($_) }) + @($other | Where-Object { -not $trusted.Contains($_) }) | Sort-Object | Select-Object -First 1)

		throw "In the solution directory, the survey report of build $($States[0].Name) names $($trusted.Count) files and that of build $($States[$index].Name) names $($other.Count), and they differ at $($differ[0]). The builds compile the same projects, so the files the analyzers read are unknown, and nothing was written."
	}

	# The comma keeps the set whole, which PowerShell would otherwise unroll into its paths.
	return ,$trusted
}

# Combines the states of the builds: the rules that ran with their findings, the followed places per rule and the calls per receiver.
# A followed count and a receiver count are per file, so a file seen twice, by the target frameworks of one project, counts once,
# and the files are added together.
function Merge-SurveyState {
	param(
		$States,

		$Pairs = @(),

		$Variants = @(),

		$VariantStates = @{}
	)

	$rules = @{}
	$off = @{}
	$partial = @{}
	$version = $null
	$outside = 0
	$followed = [hashtable]::new([System.StringComparer]::Ordinal)
	$receivers = [hashtable]::new([System.StringComparer]::Ordinal)

	foreach ($state in $States) {
		foreach ($id in $state.Enabled) {
			if ($state.Known.Contains($id)) {
				$rules[$id] = [long] $state.Findings[$id]
			}
		}

		foreach ($entry in $state.Followed.GetEnumerator()) {
			$earlier = if ($followed.ContainsKey($entry.Key)) { $followed[$entry.Key] } else { 0 }
			$followed[$entry.Key] = [System.Math]::Max([long] $entry.Value, [long] $earlier)
		}

		foreach ($entry in $state.Receivers.GetEnumerator()) {
			$earlier = if ($receivers.ContainsKey($entry.Key)) { $receivers[$entry.Key] } else { 0 }
			$receivers[$entry.Key] = [System.Math]::Max([long] $entry.Value, [long] $earlier)
		}

		# A rule off in the compilation of any one project is left out, whichever build and target framework saw it.
		foreach ($entry in $state.Off.GetEnumerator()) {
			foreach ($project in $entry.Value) {
				Add-ProjectEntry $off $entry.Key $project
			}
		}

		foreach ($entry in $state.Partial.GetEnumerator()) {
			foreach ($project in $entry.Value) {
				Add-ProjectEntry $partial $entry.Key $project
			}
		}

		$outside += $state.Outside

		if ($state.Version) {
			$version = $state.Version
		}
	}

	$disabled = @{}

	foreach ($id in $partial.Keys) {
		$disabled[$id] = [pscustomobject]@{ Where = 'in at least part of the code'; Projects = @($partial[$id]) }
	}

	foreach ($id in $off.Keys) {
		$disabled[$id] = [pscustomobject]@{ Where = 'in at least part of the code'; Projects = @($off[$id]) }
	}

	$excluded = Get-ExcludedRule -Disabled $disabled -Pairs $Pairs

	foreach ($id in $excluded.Keys) {
		$rules.Remove($id)
	}

	$followedByRule = [hashtable]::new([System.StringComparer]::Ordinal)

	foreach ($entry in $followed.GetEnumerator()) {
		$rule = $entry.Key.Substring($entry.Key.LastIndexOf('|') + 1)

		if ($rules.ContainsKey($rule)) {
			$earlier = if ($followedByRule.ContainsKey($rule)) { $followedByRule[$rule] } else { 0 }
			$followedByRule[$rule] = [long] $entry.Value + [long] $earlier
		}
	}

	$top = @(Get-TopReceiver $receivers)
	$variantResult = Get-VariantResult -Variants $Variants -StatesByKey $VariantStates -Excluded $excluded

	return [pscustomobject]@{
		Rules = $rules
		Followed = $followedByRule
		Receivers = $top
		Version = $version
		Outside = $outside
		Excluded = $excluded
		Variants = $variantResult.Results
		LeftOut = $variantResult.LeftOut
	}
}

function Get-TopReceiver {
	param($Receivers)

	$callsByName = [hashtable]::new([System.StringComparer]::Ordinal)

	foreach ($entry in $Receivers.GetEnumerator()) {
		$name = $entry.Key.Substring($entry.Key.LastIndexOf('|') + 1)
		$earlier = if ($callsByName.ContainsKey($name)) { $callsByName[$name] } else { 0 }
		$callsByName[$name] = [long] $entry.Value + [long] $earlier
	}

	$ranked = [System.Collections.Generic.List[System.Collections.DictionaryEntry]]::new()

	foreach ($entry in $callsByName.GetEnumerator()) {
		$ranked.Add($entry)
	}

	$ranked.Sort([System.Comparison[System.Collections.DictionaryEntry]] {
		param($left, $right)

		$order = $right.Value.CompareTo($left.Value)

		if ($order -ne 0) {
			return $order
		}

		return [System.StringComparer]::Ordinal.Compare($left.Key, $right.Key)
	})

	return $ranked | Select-Object -First 5
}

# Places every value reports belong to no one value.
function Measure-VariantPlaces {
	param($Variant, $States)

	$sets = @()

	foreach ($state in $States) {
		$set = New-Object 'System.Collections.Generic.HashSet[string]'

		foreach ($rule in $Variant.Rules) {
			if ($state.Places.ContainsKey($rule)) {
				$set.UnionWith($state.Places[$rule])
			}
		}

		$sets += , $set
	}

	if ($sets.Count -ne $Variant.Values.Count) {
		throw "$($Variant.Key) takes $($Variant.Values.Count) values, but $($sets.Count) builds measured it."
	}

	$common = [System.Collections.Generic.HashSet[string]]::new($sets[0])
	$differ = New-Object 'System.Collections.Generic.HashSet[string]'

	foreach ($set in $sets) {
		$common.IntersectWith($set)
		$differ.UnionWith($set)
	}

	$differ.ExceptWith($common)

	return [pscustomobject]@{
		Count = $differ.Count
		Findings = @(foreach ($set in $sets) { $set.Count - $common.Count })
	}
}

# Reads what the values of each variant key do to the code: the places where they disagree, and the places each value leaves unfollowed.
# A rule of a key also reports places that no value changes, so only the places that differ between the builds of the values count.
# StatesByKey holds, for each key, the states of the builds of its values by position, the default first.
# A key with a rule that is excluded is left out, because that rule reports nothing whatever the code does.
function Get-VariantResult {
	param($Variants, $StatesByKey, $Excluded)

	$results = New-Object System.Collections.Generic.List[object]
	$leftOut = New-Object System.Collections.Generic.List[object]

	foreach ($variant in $Variants) {
		$off = @($variant.Rules | Where-Object { $Excluded.ContainsKey($_) })

		if ($off.Count -gt 0) {
			$leftOut.Add([pscustomobject]@{ Key = $variant.Key; Rule = $off[0] })

			continue
		}

		$states = @($StatesByKey[$variant.Key])
		$places = Measure-VariantPlaces $variant $states

		# A rule that reports followed places in any build of the key reports them in all, so a build with none counts zero.
		$reports = @{}

		foreach ($rule in $variant.Rules) {
			$reports[$rule] = [bool] @($states | Where-Object { @($_.Followed.Keys | Where-Object { $_.EndsWith("|$rule", [System.StringComparison]::Ordinal) }).Count -gt 0 })
		}

		$values = @(for ($index = 0; $index -lt $states.Count; $index++) {
				$state = $states[$index]

				$counts = @(foreach ($rule in $variant.Rules) {
						$followed = $null

						if ($reports[$rule]) {
							$followed = [long] 0

							foreach ($entry in $state.Followed.GetEnumerator()) {
								if ($entry.Key.EndsWith("|$rule", [System.StringComparison]::Ordinal)) {
									$followed += [long] $entry.Value
								}
							}
						}

						[pscustomobject]@{ Rule = $rule; Findings = [long] $state.Findings[$rule]; Followed = $followed }
					})

				[pscustomobject]@{ Value = $variant.Values[$index]; Findings = $places.Findings[$index]; Rules = $counts }
			})

		$results.Add([pscustomobject]@{ Key = $variant.Key; Places = $places.Count; Values = $values })
	}

	return [pscustomobject]@{ Results = $results.ToArray(); LeftOut = $leftOut.ToArray() }
}

# The counts of the rules a value's key changes, as the members of a JSON object: the findings, and the followed places when the rule reports them.
function ConvertTo-VariantRuleJson {
	param($Counts)

	return (@($Counts) | ForEach-Object {
			$entry = "`"findings`": $($_.Findings)"

			if ($null -ne $_.Followed) {
				$entry += ", `"followed`": $($_.Followed)"
			}

			"`"$($_.Rule)`": { $entry }"
		}) -join ', '
}

# Writes the file of the contract, one rule to a line, as text, so the layout is the same in every PowerShell.
function ConvertTo-SurveyJson {
	param($Merged, $Source)

	$json = New-Object System.Text.StringBuilder
	$null = $json.Append("{`n")
	$null = $json.Append("  `"format`": $surveyFormat,`n")
	$null = $json.Append("  `"product`": `"csharp`",`n")
	$null = $json.Append("  `"generator`": `"survey.ps1`",`n")
	$version = if ($Merged.Version) { $Merged.Version } else { 'unknown' }
	$null = $json.Append("  `"analyzersVersion`": $(ConvertTo-JsonString $version),`n")
	$null = $json.Append("  `"files`": $($Source.Files),`n")
	$null = $json.Append("  `"lines`": $($Source.Lines),`n")
	$null = $json.Append("  `"rules`": {`n")

	$ids = @($Merged.Rules.Keys | Sort-Object { $_ } -CaseSensitive)

	for ($index = 0; $index -lt $ids.Count; $index++) {
		$id = $ids[$index]
		$entry = "`"findings`": $($Merged.Rules[$id])"

		if ($Merged.Followed.ContainsKey($id)) {
			$entry += ", `"followed`": $($Merged.Followed[$id])"
		}

		$separator = if ($index -lt $ids.Count - 1) { ',' } else { '' }
		$null = $json.Append("    `"$id`": { $entry }$separator`n")
	}

	$null = $json.Append("  },`n")

	if (@($Merged.Variants).Count -eq 0) {
		$null = $json.Append("  `"variants`": {},`n")
	}
	else {
		$null = $json.Append("  `"variants`": {`n")
		$keys = @($Merged.Variants)

		for ($index = 0; $index -lt $keys.Count; $index++) {
			$variant = $keys[$index]
			$values = (@($variant.Values) | ForEach-Object { "$(ConvertTo-JsonString $_.Value): { `"findings`": $($_.Findings), `"rules`": { $(ConvertTo-VariantRuleJson $_.Rules) } }" }) -join ', '
			$separator = if ($index -lt $keys.Count - 1) { ',' } else { '' }
			$null = $json.Append("    $(ConvertTo-JsonString $variant.Key): { `"places`": $($variant.Places), `"values`": { $values } }$separator`n")
		}

		$null = $json.Append("  },`n")
	}

	$null = $json.Append("  `"lineLengths`": { `"bucket`": $bucketSize, `"counts`": [$($Source.Counts -join ', ')], `"over`": $($Source.Over) },`n")

	$receiverText = ($Merged.Receivers | ForEach-Object { "{ `"name`": $(ConvertTo-JsonString $_.Key), `"calls`": $($_.Value) }" }) -join ', '
	$null = $json.Append("  `"receivers`": [$receiverText]`n")
	$null = $json.Append("}`n")

	return $json.ToString()
}

# Returns the rules to leave out: each rule the compiler found off, for the whole compilation or for part of it,
# and the partner of a pair half it found off. Each entry names the rule it stands for, so a partner can say why it is gone.
function Get-ExcludedRule {
	param($Disabled, $Pairs)

	$excluded = @{}

	foreach ($id in $Disabled.Keys) {
		$excluded[$id] = [pscustomobject]@{ Because = $id; Where = $Disabled[$id].Where; Projects = $Disabled[$id].Projects }
	}

	foreach ($id in @($Disabled.Keys)) {
		foreach ($pair in $Pairs) {
			$partner = if ($pair.First -ceq $id) { $pair.Second } elseif ($pair.Second -ceq $id) { $pair.First } else { $null }

			if ($partner -and -not $excluded.ContainsKey($partner)) {
				$excluded[$partner] = [pscustomobject]@{ Because = $id; Where = $Disabled[$id].Where; Projects = $Disabled[$id].Projects }
			}
		}
	}

	return $excluded
}

# Replacing the directory entry leaves every other name of a hard-linked file untouched.
function Write-SurveyFile {
	param([string] $Path, [string] $Text)

	$temp = Join-Path ([System.IO.Path]::GetDirectoryName($Path)) ([System.IO.Path]::GetRandomFileName())

	$exists = [System.IO.File]::Exists($Path)

	if ($exists -and ([System.IO.File]::GetAttributes($Path) -band [System.IO.FileAttributes]::ReparsePoint)) {
		throw "The survey cannot replace a symbolic link at $Path."
	}

	$stream = [System.IO.File]::Open($temp, [System.IO.FileMode]::CreateNew)

	try {
		if ($exists -and -not $caseInsensitivePaths -and [System.Environment]::Version.Major -ge 7) {
			[System.IO.File]::SetUnixFileMode($temp, [System.IO.File]::GetUnixFileMode($Path))
		}

		$bytes = $utf8.GetBytes($Text)
		$stream.Write($bytes, 0, $bytes.Length)
		$stream.Dispose()

		if ($exists) {
			[System.IO.File]::Replace($temp, $Path, [NullString]::Value)
		}
		else {
			[System.IO.File]::Move($temp, $Path)
		}
	}
	finally {
		$stream.Dispose()
		[System.IO.File]::Delete($temp)
	}
}

function Invoke-Survey {
	param([string] $SolutionPath)

	if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) {
		throw 'dotnet is not on the path. Install the .NET SDK.'
	}

	if (-not (Test-Path -LiteralPath $SolutionPath -PathType Leaf)) {
		throw "$SolutionPath is not a solution or project file."
	}

	$solutionFull = (Resolve-Path -LiteralPath $SolutionPath).Path
	$directory = [System.IO.Path]::GetDirectoryName($solutionFull)
	$pairs = Get-PairList
	$pairIds = @($pairs | ForEach-Object { $_.First; $_.Second })
	$variants = @(Get-VariantList)
	$tracked = New-Object 'System.Collections.Generic.HashSet[string]'

	foreach ($variant in $variants) {
		$tracked.UnionWith([string[]] $variant.Rules)
	}

	$work = New-TemporaryDirectory 'stanza-survey-'
	$previousNodeReuse = $env:MSBUILDDISABLENODEREUSE
	$env:MSBUILDDISABLENODEREUSE = '1'

	try {
		$firsts = @($pairs | ForEach-Object { $_.First })

		$builds = @(
			@{ Name = 'A'; Enabled = $firsts; Singles = $true; Keys = @(); Counts = $true; Text = 'the first half of every pair and every rule without a partner' }
			@{ Name = 'B'; Enabled = @($pairs | ForEach-Object { $_.Second }); Singles = $false; Keys = @(); Counts = $false; Text = 'the second half of every pair' }
		)

		# Each build of a variant has the rules of build A, so the values of a key are compared among the same enabled rules.
		$variantBuilds = @(Get-VariantBuild $variants)

		for ($index = 0; $index -lt $variantBuilds.Count; $index++) {
			$lines = @()
			$names = @()

			foreach ($key in $variantBuilds[$index].Positions.Keys) {
				$variant = @($variants | Where-Object { $_.Key -ceq $key })[0]
				$value = $variant.Values[$variantBuilds[$index].Positions[$key]]
				$lines += "$key = $value"
				$names += "$key at $value"
			}

			$builds += @{ Name = [string] [char] (67 + $index); Enabled = $firsts; Singles = $true; Keys = $lines; Counts = $true; Text = "the rules of build A, with $($names -join ', ')" }
		}

		$states = @()
		$variantStates = @()

		foreach ($build in $builds) {
			$buildDirectory = Join-Path $work $build.Name
			$null = New-Item -ItemType Directory -Path $buildDirectory
			$files = New-BuildFile -Directory $buildDirectory -Build $build.Name -Enabled $build.Enabled -WithSingles $build.Singles -PairIds $pairIds -KeyLines $build.Keys

			if ($build.Name -eq 'A') {
				Assert-NoChainedTargets (Get-ProjectFile $solutionFull) -BuildProperties (Get-SurveyBuildProperty $files.Props)
			}

			Write-Host "Build $($build.Name) at level none: $($build.Text)."
			Invoke-SurveyBuild -SolutionPath $solutionFull -Name $build.Name -Files $files
			$state = Get-SurveyState -Directory $buildDirectory -Name $build.Name -Counts $build.Counts -Tracked $tracked

			if ($states.Count -lt 2) {
				$states += $state
			}
			else {
				$variantStates += $state
			}
		}

		# The states of the builds of each key's values, the default first, which is build A.
		$statesByKey = @{}

		foreach ($variant in $variants) {
			$statesByKey[$variant.Key] = New-Object object[] $variant.Values.Count
			$statesByKey[$variant.Key][0] = $states[0]
		}

		for ($index = 0; $index -lt $variantBuilds.Count; $index++) {
			foreach ($key in $variantBuilds[$index].Positions.Keys) {
				$statesByKey[$key][$variantBuilds[$index].Positions[$key]] = $variantStates[$index]
			}
		}

		$named = $states[0].Files
		$read = Get-ReadFile -States ($states + $variantStates) -Directory $directory

		Write-Host 'Counting the lines of the C# files the analyzers read in the solution directory.'
		$source = Measure-Source -Directory $directory -Files $read

		foreach ($state in ($states + $variantStates)) {
			Complete-SurveyState -State $state -Counted $source.Set
		}

		$merged = Merge-SurveyState -States $states -Pairs $pairs -Variants $variants -VariantStates $statesByKey

		# The compiler's own answer, from the error logs, says which rules are off: a rule that is off reports nothing whatever the code does,
		# which would read as code that follows its partner.
		foreach ($id in ($merged.Excluded.Keys | Sort-Object { $_ })) {
			$entry = $merged.Excluded[$id]

			if ($entry.Because -cne $id) {
				continue
			}

			$partner = $merged.Excluded.Keys | Where-Object { $_ -cne $id -and $merged.Excluded[$_].Because -ceq $id } | Select-Object -First 1
			$with = if ($partner) { ", and $partner, its partner, with it" } else { '' }

			Write-Host "$($entry.Projects -join ', ') turns off $id $($entry.Where), so the survey leaves it out$with." -ForegroundColor Yellow
		}

		foreach ($left in $merged.LeftOut) {
			Write-Host "The survey leaves $($left.Key) out, because $($left.Rule), a rule that it changes, is off in at least part of the code." -ForegroundColor Yellow
		}

		foreach ($warning in (Get-ReportGapWarning $states)) {
			Write-Host $warning -ForegroundColor Yellow
		}

		if ($merged.Rules.Count -eq 0) {
			throw 'No Stanza rule ran in the builds. Check that the projects reference Nickelony.Stanza.Analyzers and that it restored.'
		}

		if ($named.Count -eq 0) {
			throw 'The survey report ZA1103 named no file, so the files the analyzers read are unknown, and nothing was written. Check that the package holds ZA1103 and that no setting turns ZA1103 or stanza_survey off.'
		}

		if ($source.Files -eq 0) {
			$first = @($named | Sort-Object | Select-Object -First 1)[0]

			throw "The survey report ZA1103 names $($named.Count) files, but none lies in the solution directory, which the survey spells $(Get-InsidePrefix $directory), while the first file named is $first. Nothing was written."
		}

		if ($merged.Outside -gt 0) {
			Write-Host "$($merged.Outside) findings lie in files that the survey report ZA1103 does not name as read, or outside the solution directory, and are left out." -ForegroundColor Yellow
		}

		$json = ConvertTo-SurveyJson -Merged $merged -Source $source

		$target = Join-Path $directory 'stanza-survey.json'
		Write-SurveyFile $target $json

		Write-Host "Wrote $target with $($merged.Rules.Count) rules and $(@($merged.Variants).Count) settings over $($source.Files) files and $($source.Lines) lines."
	}
	finally {
		$env:MSBUILDDISABLENODEREUSE = $previousNodeReuse
		Remove-Directory $work
	}
}

# ---------------------------------------------------------------------------------------------------------------------
# Check
# ---------------------------------------------------------------------------------------------------------------------

function Invoke-Git {
	param(
		[string] $Directory,
		[string[]] $Arguments
	)

	# The worktree checkout can run hooks too, so every Git command here disables them.
	$output = @(& git -C $Directory -c user.name=stanza-survey -c user.email=stanza-survey@localhost.invalid -c commit.gpgsign=false -c core.safecrlf=false -c core.hooksPath=/dev/null @Arguments)

	if ($LASTEXITCODE -ne 0) {
		throw "git $($Arguments -join ' ') failed with exit code $LASTEXITCODE.`n$($output -join "`n")"
	}

	return $output
}

# Lists the uncommitted changes the worktree would not hold: a source, a project file or a setting file that has changed.
function Get-UncommittedSourceChange {
	param([string] $Root)

	$matters = '(?i)\.(cs|csx|cshtml|razor|csproj|props|targets|slnx?|globalconfig|ruleset)$|^(\.editorconfig|global\.json|nuget\.config|dotnet-tools\.json|\.csharpierrc(\.\w+)?|\.csharpierignore)$'
	$changes = New-Object System.Collections.Generic.List[string]

	# Report both sides of a rename separately. NUL separates paths even when a file name contains a newline.
	$status = (Invoke-Git $Root @('status', '--porcelain=v1', '--no-renames', '--untracked-files=all', '-z')) -join "`n"

	foreach ($record in ($status -split "`0")) {
		if (-not $record) {
			continue
		}

		$path = $record.Substring(3)

		if ($path.Substring($path.LastIndexOf('/') + 1) -match $matters) {
			$changes.Add($path)
		}
	}

	return $changes
}

function Find-FormatCommand {
	param([string] $WorktreeDirectory, [string] $RunDirectory, [string[]] $StanzaFormat)

	# `powershell -File` passes `dotnet,tool.dll` as one string, so each value is split on its commas.
	$given = @($StanzaFormat | ForEach-Object { $_ -split ',' } | Where-Object { $_.Trim().Length -gt 0 })

	if ($given.Count -gt 0) {
		return $given
	}

	if (Get-Command stanza-format -ErrorAction SilentlyContinue) {
		return @('stanza-format')
	}

	$directory = [System.IO.DirectoryInfo]::new($RunDirectory.TrimEnd([System.IO.Path]::DirectorySeparatorChar))

	:search while ($directory) {
		foreach ($name in '.config/dotnet-tools.json', 'dotnet-tools.json') {
			$manifest = Join-Path $directory.FullName $name

			if (-not (Test-Path -LiteralPath $manifest -PathType Leaf)) {
				continue
			}

			$config = Get-Content -LiteralPath $manifest -Raw -Encoding UTF8 | ConvertFrom-Json
			$tools = Get-Property $config 'tools'

			# The SDK resolves a command by name from the run directory, even after restoring a specific manifest.
			if ($null -ne $tools) {
				foreach ($package in $tools.PSObject.Properties) {
					if ($package.Name -ne 'nickelony.stanza.format' -and @(Get-Property $package.Value 'commands') -contains 'stanza-format') {
						throw "$manifest assigns stanza-format to $($package.Name). Use -StanzaFormat to name the formatter."
					}
				}
			}

			$tool = Get-Property $tools 'nickelony.stanza.format'

			if (@(Get-Property $tool 'commands') -contains 'stanza-format') {
				Push-Location -ErrorAction Stop

				try {
					Set-Location -LiteralPath $directory.FullName -ErrorAction Stop
					& dotnet tool restore --tool-manifest $manifest | Out-Null

					if ($LASTEXITCODE -ne 0) {
						throw "dotnet tool restore failed with exit code $LASTEXITCODE."
					}
				}
				finally {
					Pop-Location
				}

				return @('dotnet', 'tool', 'run', 'stanza-format', '--')
			}

			if (Get-Property $config 'isRoot') {
				break search
			}
		}

		if ($directory.FullName -eq $WorktreeDirectory) {
			break
		}

		$directory = $directory.Parent
	}

	throw ('stanza-format is neither on the path nor in a tool manifest of the repository. ' +
		'Install it with `dotnet tool install Nickelony.Stanza.Format --global`. For a prerelease, append `--version <version>` with the full suffix.')
}

# Runs `stanza-format --all` in the worktree and returns its exit code. A level of none comes from a targets file that sets StanzaLevel
# after the projects do, so a level a project sets cannot keep a rule on in the baseline.
function Invoke-FormatRun {
	param(
		[string] $Directory,
		[string[]] $Command,
		[string] $SolutionArgument,
		[string] $TargetsFile
	)

	$arguments = @($Command | Select-Object -Skip 1) + @('--all')

	if ($SolutionArgument) {
		$arguments += $SolutionArgument
	}

	$previousTargets = $env:CustomAfterDirectoryBuildTargets
	$previousReuse = $env:MSBUILDDISABLENODEREUSE

	# Push-Location with a path pushes even when entry fails, so change directory inside the try.
	Push-Location -ErrorAction Stop

	try {
		Set-Location -LiteralPath $Directory -ErrorAction Stop

		if ($TargetsFile) {
			$env:CustomAfterDirectoryBuildTargets = $TargetsFile
		}

		$env:MSBUILDDISABLENODEREUSE = '1'
		$executable = $Command[0]
		$output = @(& $executable @arguments)
		$exitCode = $LASTEXITCODE
	}
	finally {
		$env:CustomAfterDirectoryBuildTargets = $previousTargets
		$env:MSBUILDDISABLENODEREUSE = $previousReuse
		Pop-Location
	}

	foreach ($line in $output) {
		Write-Verbose $line
	}

	# Exit code 1 means the settle check still finds work after the run, which leaves the files as written, and the run says it checked.
	# Any other code, and a code of 1 from a run that never reached the settle check, such as a tool that did not start, leaves nothing to count.
	$settleLine = 'Checking the formatted files, so a run that did not settle says so.'

	if ($exitCode -ne 0 -and -not ($exitCode -eq 1 -and @($output | Where-Object { "$_" -ceq $settleLine }).Count -gt 0)) {
		throw "stanza-format exited with code $exitCode.`n$(($output | Select-Object -Last 25) -join "`n")"
	}

	if ($exitCode -eq 1) {
		Write-Host 'stanza-format reported work it could not settle (exit code 1); the result counts what it wrote.' -ForegroundColor Yellow
	}
}

function Add-ProposalFile {
	param(
		[string] $Directory,
		[string] $ProposalPath
	)

	$target = Join-Path $Directory '.editorconfig'
	$text = [System.IO.File]::ReadAllText($ProposalPath)

	if (Test-Path -LiteralPath $target -PathType Leaf) {
		$existing = [System.IO.File]::ReadAllText($target)
		$newLine = if ($existing.Contains("`r`n")) { "`r`n" } else { "`n" }
		$joined = $existing

		if ($joined.Length -gt 0 -and -not $joined.EndsWith("`n")) {
			$joined += $newLine
		}

		$text = $joined + $newLine + ($text -replace "`r?`n", $newLine)
	}

	Write-SurveyFile $target $text
}

# Without -z, Git quotes tabs and newlines in paths and prints a rename on one row.
function Measure-CheckDiff {
	param([string[]] $Rows)

	$files = 0
	$lines = [long] 0

	foreach ($row in $Rows) {
		if ($row -match '^([0-9]+)\t([0-9]+)\t.+$') {
			$lines += [long] $Matches[1] + [long] $Matches[2]
		}
		elseif ($row -notmatch '^-\t-\t.+$') {
			throw "Unexpected git diff --numstat output: $row"
		}

		# Git gives a binary file two dashes and no line count.
		$files++
	}

	return [pscustomobject]@{ Files = $files; Lines = $lines }
}

function Write-CheckResult {
	param([string] $Worktree, [string] $Baseline, [string] $ProposalCommit, [string] $Prefix)

	# The proposal itself changes its .editorconfig, so leave that file out of both diffs.
	$range = @($Baseline, $ProposalCommit, '--', '.', ":(exclude,top,literal)$Prefix.editorconfig")
	$count = Measure-CheckDiff @(Invoke-Git $Worktree (@('diff', '--numstat') + $range))

	Write-Host 'git diff --shortstat baseline proposal'
	$stat = ((Invoke-Git $Worktree (@('diff', '--shortstat') + $range)) -join '').Trim()

	if ($stat) {
		Write-Host $stat
	}
	else {
		Write-Host '0 files changed'
	}

	$lineWord = if ($count.Lines -eq 1) { 'line' } else { 'lines' }
	$fileWord = if ($count.Files -eq 1) { 'file' } else { 'files' }
	Write-Host "Result: $($count.Lines) $lineWord in $($count.Files) $fileWord"
}

function Get-RepositoryPath {
	param([string] $Root, [string] $Path)

	$prefix = $Root.TrimEnd([System.IO.Path]::DirectorySeparatorChar) + [System.IO.Path]::DirectorySeparatorChar
	$comparison = if ($caseInsensitivePaths) { [System.StringComparison]::OrdinalIgnoreCase } else { [System.StringComparison]::Ordinal }

	if (-not $Path.StartsWith($prefix, $comparison) -or $Path.Length -eq $prefix.Length) {
		throw "$Path is outside the repository $Root."
	}

	return $Path.Substring($prefix.Length)
}

function Invoke-Check {
	param(
		[string] $ProposalPath,
		[string] $SolutionPath,
		[string] $ProposalLevel,
		[string] $ProposalFormatter
	)

	if (-not (Get-Command git -ErrorAction SilentlyContinue)) {
		throw 'git is not on the path, and the check needs it.'
	}

	if (-not (Test-Path -LiteralPath $ProposalPath -PathType Leaf)) {
		throw "The proposal file $ProposalPath does not exist."
	}

	$proposalFull = (Resolve-Path -LiteralPath $ProposalPath).Path
	$here = (Get-Location).ProviderPath

	$rootLines = @(& git -C $here rev-parse --show-toplevel 2>$null)

	if ($LASTEXITCODE -ne 0 -or $rootLines.Count -eq 0) {
		throw "$here is not inside a git repository. The check works in a git worktree of HEAD, so run it in the repository of your solution."
	}

	$root = [System.IO.Path]::GetFullPath($rootLines[0])
	$prefix = (Invoke-Git $here @('rev-parse', '--show-prefix')) -join "`n"

	$changes = @(Get-UncommittedSourceChange $root)

	if ($changes.Count -gt 0) {
		$listed = ($changes | Select-Object -First 5) -join ', '

		throw "The working tree has uncommitted changes that the worktree of HEAD would not hold: $listed. Commit them first, so the check sees your code."
	}

	$solutionRelative = $null
	$projectPath = $here

	if ($SolutionPath) {
		$projectPath = (Resolve-Path -LiteralPath $SolutionPath -ErrorAction Stop).ProviderPath
		$solutionRelative = Get-RepositoryPath $root $projectPath
	}

	Assert-NoChainedTargets (Get-ProjectFile $projectPath)

	$work = New-TemporaryDirectory 'stanza-check-'
	$worktree = Join-Path $work 'worktree'
	$added = $false

	try {
		$null = Invoke-Git $root @('worktree', 'add', '-q', '--detach', $worktree, 'HEAD')
		$added = $true

		$solutionArgument = if ($solutionRelative) { Join-Path $worktree $solutionRelative } else { $null }
		$runDirectory = if ($prefix) { Join-Path $worktree $prefix } else { $worktree }

		if (-not (Test-Path -LiteralPath $runDirectory -PathType Container)) {
			throw "The current directory $here is absent from HEAD. Run the check from a directory in the worktree of HEAD."
		}

		$command = Find-FormatCommand $worktree $runDirectory $StanzaFormat

		$levelNone = Join-Path $work 'level-none.targets'
		[System.IO.File]::WriteAllText($levelNone, "<Project>`n`t<PropertyGroup>`n`t`t<StanzaLevel>none</StanzaLevel>`n`t</PropertyGroup>`n</Project>`n", $utf8)

		Invoke-FormatRun -Directory $runDirectory -Command $command -SolutionArgument $solutionArgument -TargetsFile $levelNone
		$null = Invoke-Git $worktree @('add', '-A')
		$null = Invoke-Git $worktree @('commit', '-q', '--allow-empty', '-m', 'Baseline: stanza-format --all at level none')
		$baseline = (Invoke-Git $worktree @('rev-parse', 'HEAD')) -join ''
		Write-Host 'Committed the baseline: stanza-format --all at level none'

		Add-ProposalFile -Directory $runDirectory -ProposalPath $proposalFull

		# The proposal's level and formatter live in MSBuild properties and not in the .editorconfig, so they come from a targets file
		# that sets them after the projects do, as the baseline's does. Without either switch the projects' own values stand.
		$proposalTargets = $null

		if ($ProposalLevel -or $ProposalFormatter) {
			$properties = ''

			if ($ProposalLevel) {
				$properties += "`t`t<StanzaLevel>$ProposalLevel</StanzaLevel>`n"
			}

			if ($ProposalFormatter) {
				$properties += "`t`t<StanzaFormatter>$ProposalFormatter</StanzaFormatter>`n"
			}

			$proposalTargets = Join-Path $work 'proposal.targets'
			[System.IO.File]::WriteAllText($proposalTargets, "<Project>`n`t<PropertyGroup>`n$properties`t</PropertyGroup>`n</Project>`n", $utf8)
		}

		Invoke-FormatRun -Directory $runDirectory -Command $command -SolutionArgument $solutionArgument -TargetsFile $proposalTargets
		$null = Invoke-Git $worktree @('add', '-A')
		$null = Invoke-Git $worktree @('commit', '-q', '--allow-empty', '-m', 'Proposal: stanza-format --all with the proposal')
		$proposalCommit = (Invoke-Git $worktree @('rev-parse', 'HEAD')) -join ''
		Write-Host "Committed the proposal: stanza-format --all with $([System.IO.Path]::GetFileName($proposalFull))"

		Write-CheckResult $worktree $baseline $proposalCommit $prefix
	}
	finally {
		if ($added) {
			try {
				$null = Invoke-Git $root @('worktree', 'remove', '--force', $worktree)
				$added = $false
			}
			catch {
				Write-Warning "Could not remove the temporary worktree $worktree. $($_.Exception.Message)"
			}
		}

		if (-not $added) {
			Remove-Directory $work
		}
	}
}

$exitCode = 0

try {
	if ($Check) {
		Invoke-Check -ProposalPath $Proposal -SolutionPath $Solution -ProposalLevel $Level -ProposalFormatter $Formatter
	}
	else {
		Invoke-Survey -SolutionPath $Solution
	}
}
catch {
	Write-Host $_.Exception.Message -ForegroundColor Red
	$exitCode = 1
}

exit $exitCode
