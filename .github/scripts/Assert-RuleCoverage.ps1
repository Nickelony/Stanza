#Requires -Version 5.1

# The analyzer cleanup writes its verdict only when the gate requests one in a fresh results directory.
[CmdletBinding()]
param(
	[Parameter(Mandatory = $true)]
	[string] $Results
)

$ErrorActionPreference = 'Stop'
Set-StrictMode -Version Latest

$marker = Join-Path $Results 'rule-coverage.txt'

if (-not (Test-Path -LiteralPath $marker -PathType Leaf)) {
	throw "The analyzer cleanup left no rule coverage verdict in $Results."
}

$verdict = Get-Content -Raw -LiteralPath $marker

if ([string]::IsNullOrEmpty($verdict) -or $verdict -cnotmatch '\Ajudged [1-9][0-9]* runs\z') {
	throw "The analyzer cleanup did not confirm rule coverage in $marker. Verdict '$verdict'."
}

Write-Host "Rule coverage guard $verdict."
