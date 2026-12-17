#Requires -Version 5.1
<#
.SYNOPSIS
	Reads the version a release tag names.

.DESCRIPTION
	Returns the version of a tag in the form v<major>.<minor>.<patch> with an optional `-` suffix, without the `v`.
	The suffix holds dot-separated prerelease identifiers. Numeric components take no leading zeros.

.PARAMETER Tag
	The tag name, such as v0.9.0 or v0.9.0-rc.1.

.EXAMPLE
	./.github/scripts/Get-ReleaseVersion.ps1 -Tag v0.9.0
#>
[CmdletBinding()]
param(
	[Parameter(Mandatory = $true)]
	[string] $Tag
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

# One leading `v` is dropped; trimming repeated prefixes could accept a malformed tag.
$number = '(?:0|[1-9][0-9]*)'
$identifier = "(?:$number|[0-9]*[A-Za-z-][0-9A-Za-z-]*)"
$match = [regex]::Match($Tag, "^v(?<version>(?<core>$number\.$number\.$number)(?:-$identifier(?:\.$identifier)*)?)\z")
$core = $null

if (-not $match.Success -or -not [version]::TryParse($match.Groups['core'].Value, [ref] $core)) {
	throw "The tag '$Tag' is not a v-prefixed version, so it cannot be released."
}

return $match.Groups['version'].Value
