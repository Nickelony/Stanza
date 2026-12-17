#Requires -Version 5.1

# Resolves the newest listed stable versions together so the analyzer tests never fall back to one of the pins.
[CmdletBinding()]
param()

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

function Find-NewestVersion([string] $Package) {
	$index = Invoke-RestMethod -Uri "https://api.nuget.org/v3/registration5-gz-semver2/$($Package.ToLowerInvariant())/index.json"
	$newest = $null

	foreach ($page in $index.items) {
		# NuGet omits items when the page is a link and treats an absent listed property as true.
		if (-not $page.PSObject.Properties['items']) {
			$page = Invoke-RestMethod -Uri $page.'@id'
		}

		if (-not $page.items) {
			throw "nuget.org returned an empty registration page for $Package."
		}

		foreach ($item in $page.items) {
			$entry = $item.catalogEntry

			if ($entry.PSObject.Properties['listed'] -and -not $entry.listed) {
				continue
			}

			# Build metadata can contain a hyphen and takes no part in version order.
			$number = ($entry.version -split '\+', 2)[0]

			if ($number -notmatch '-') {
				$candidate = [version] $number

				if ($candidate -gt $newest) {
					$newest = $candidate
				}
			}
		}
	}

	if (-not $newest) {
		throw "nuget.org lists no stable version of $Package."
	}

	Write-Host "$Package $newest"
	return $newest.ToString()
}

[pscustomobject]@{
	Roslyn = Find-NewestVersion 'Microsoft.CodeAnalysis.CSharp'
	Composition = Find-NewestVersion 'System.Composition'
}
