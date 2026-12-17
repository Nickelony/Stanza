#Requires -Version 5.1
<#
.SYNOPSIS
	Reads which product a JS, Python, Rust or Lua release tag names, and checks that the product is ready for it.

.DESCRIPTION
	A tag is the prefix of a product and a version: js-v, py-v, rust-v or lua-v, such as js-v1.0.0-rc.1.
	Returns the product, its title, the version of the tag and the notes of its changelog.
	Fails when a package states another version, still carries the marker that keeps it off its registry,
	or when the changelog of the product is not ready, as Assert-ChangelogReleased.ps1 checks.

.PARAMETER Tag
	The tag name.

.PARAMETER Root
	The root of the repository to read; defaults to this one.

.EXAMPLE
	./.github/scripts/Get-PackageRelease.ps1 -Tag py-v1.0.0-rc.1
#>
[CmdletBinding()]
param(
	[Parameter(Mandatory = $true)]
	[string] $Tag,

	[string] $Root = (Join-Path $PSScriptRoot '../..')
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

# The version pattern reads the version out of the file. The marker, where there is one, stops a publish by accident.
$npm = @{ Version = '(?m)^\t"version": "(?<version>[^"]+)"'; Marker = '(?m)^\t"private": true' }

$products = @{
	js = @{
		Title = 'JS Stanza'
		Changelog = 'js/CHANGELOG.md'
		Files = [ordered]@{ 'js/eslint-plugin/package.json' = $npm; 'js/stylelint-config/package.json' = $npm }
	}

	py = @{
		Title = 'Python Stanza'
		Changelog = 'py/CHANGELOG.md'

		Files = [ordered]@{
			'py/src/nickelony_stanza/__init__.py' = @{ Version = '(?m)^__version__ = "(?<version>[^"]+)"' }
			'py/pyproject.toml' = @{ Marker = 'Private :: Do Not Upload' }
		}
	}

	rust = @{
		Title = 'Stanza for Rust'
		Changelog = 'rust/crates/stanza-rust/CHANGELOG.md'
		Files = [ordered]@{ 'rust/crates/stanza-rust/Cargo.toml' = @{ Version = '(?m)^version = "(?<version>[^"]+)"' } }
	}

	lua = @{
		Title = 'Stanza for Lua'
		Changelog = 'rust/crates/stanza-lua/CHANGELOG.md'
		Files = [ordered]@{ 'rust/crates/stanza-lua/Cargo.toml' = @{ Version = '(?m)^version = "(?<version>[^"]+)"' } }
	}
}

$name, $rest = $Tag -csplit '-', 2

if (-not $products.ContainsKey($name) -or $name -cne $name.ToLowerInvariant() -or -not $rest) {
	throw "The tag '$Tag' names no product; use js-v, py-v, rust-v or lua-v and a version."
}

$product = $products[$name]
$version = & (Join-Path $PSScriptRoot 'Get-ReleaseVersion.ps1') -Tag $rest
$expected = $version

# Python writes the prerelease 1.0.0-rc.1 as 1.0.0rc1.
if ($name -eq 'py' -and $version.Contains('-')) {
	if ($version -cnotmatch '^(?<core>[^-]+)-(?<kind>alpha|beta|rc)\.(?<number>\d+)$') {
		throw "Python has no form for the prerelease $version; use alpha.N, beta.N or rc.N."
	}

	$kind = @{ alpha = 'a'; beta = 'b'; rc = 'rc' }[$Matches['kind']]
	$expected = $Matches['core'] + $kind + $Matches['number']
}

foreach ($file in $product.Files.Keys) {
	$checks = $product.Files[$file]
	$text = [System.IO.File]::ReadAllText((Join-Path (Resolve-Path -LiteralPath $Root).ProviderPath $file))

	if ($checks.ContainsKey('Version')) {
		$match = [regex]::Match($text, $checks.Version)

		if (-not $match.Success -or $match.Groups['version'].Value -cne $expected) {
			throw "$file states the version '$($match.Groups['version'].Value)', but the tag $Tag needs '$expected'."
		}
	}

	if ($checks.ContainsKey('Marker') -and $text -match $checks.Marker) {
		throw "$file still carries '$($Matches[0].Trim())', which keeps the package off its registry."
	}
}

$changelog = Join-Path $Root $product.Changelog

& (Join-Path $PSScriptRoot 'Assert-ChangelogReleased.ps1') -Version $version -Path $changelog -TagPrefix "$name-v" | Out-Null

return [pscustomobject]@{
	Product = $name
	Title = $product.Title
	Version = $version
	Notes = & (Join-Path $PSScriptRoot 'Get-ChangelogNotes.ps1') -Version $version -Path $changelog
}
