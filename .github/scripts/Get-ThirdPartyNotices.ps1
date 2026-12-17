#Requires -Version 5.1
<#
.SYNOPSIS
	Writes the notices of the crates built into a Rust program.

.DESCRIPTION
	Returns the text of THIRD-PARTY.txt: each crate with its license and its source, and then each license file the crates carry.
	The licenses ask for their notices to go out with the program.
	A text that several crates carry is written once, below the names of all of them.
	A crate that carries no license file is named, so a reader can find the terms at its source.

.PARAMETER Crate
	The crates as `cargo tree --prefix none --format '{p} | {l} | {r}'` lists them.

.PARAMETER Package
	The packages of `cargo metadata`, whose manifest paths say where each crate is.

.PARAMETER Program
	The name of the program the notices are for.
#>
[CmdletBinding()]
param(
	[Parameter(Mandatory = $true)]
	[string[]] $Crate,

	[Parameter(Mandatory = $true)]
	[object[]] $Package,

	[Parameter(Mandatory = $true)]
	[string] $Program
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

# The crates of the workspace are under the license beside this file, and a crate that cargo has shown ends in a star.
$crates = @($Crate -replace ' \(\*\)$' -replace ' \(proc-macro\)' | Where-Object { $_ -notmatch '^stanza-' } | Sort-Object -Unique)

$texts = [ordered]@{}
$bare = @()

foreach ($line in $crates) {
	if ($line -notmatch '^(?<name>\S+) v(?<version>\S+)') {
		throw "'$line' names no crate and version."
	}

	$name = $Matches['name']
	$version = $Matches['version']
	$found = @($Package | Where-Object { $_.name -ceq $name -and $_.version -ceq $version })

	if ($found.Count -ne 1) {
		throw "cargo metadata names $($found.Count) packages for $name $version."
	}

	$directory = Split-Path $found[0].manifest_path
	$files = @(Get-ChildItem -LiteralPath $directory -File | Where-Object { $_.Name -match '^(LICEN[CS]E|COPYING|COPYRIGHT|NOTICE|UNLICENSE)' } | Sort-Object Name)

	if ($files.Count -eq 0) {
		$bare += "$name $version"
	}

	foreach ($file in $files) {
		$text = [System.IO.File]::ReadAllText($file.FullName).Replace("`r`n", "`n").Trim()

		# Copies of one text differ in their line breaks and indentation alone.
		$key = $text -replace '\s+', ' '

		if (-not $texts.Contains($key)) {
			$texts[$key] = @{ Text = $text; Names = @() }
		}

		$texts[$key].Names += "$name $version ($($file.Name))"
	}
}

$rule = '=' * 80
$parts = @("$Program is built with these crates. Each line gives the crate, its license and where its source is.`n`n$($crates -join "`n")")
$parts += 'The program also holds the Rust standard library, whose notices are in RUST-LIBRARY.html.'

if ($bare.Count -gt 0) {
	$parts += "These crates carry no license file of their own, so their terms are the license named above: $($bare -join ', ')."
}

foreach ($entry in $texts.Values) {
	$parts += "$rule`n$($entry.Names -join "`n")`n$rule`n`n$($entry.Text)"
}

return ($parts -join "`n`n") + "`n"
