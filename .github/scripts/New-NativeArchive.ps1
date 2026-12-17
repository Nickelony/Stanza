#Requires -Version 5.1
<#
.SYNOPSIS
	Builds stanza-rs or stanza-lua for one target and packs it for a GitHub release.

.DESCRIPTION
	Runs in the directory of the Rust workspace and installs the target for the pinned toolchain first.
	The archive holds the program, the license, the notices of each crate built in and those of the Rust standard library.
	It is a .zip for Windows and a .tar.gz elsewhere, and a .sha256 file beside it holds its checksum.
	Runs the program when the target is the machine's own, and fails when it does not print the version.

.PARAMETER Product
	The product of the release tag: rust or lua.

.PARAMETER Version
	The version the program must print.

.PARAMETER Target
	The Rust target triple.

.PARAMETER Output
	The directory to write the archive to.

.EXAMPLE
	../.github/scripts/New-NativeArchive.ps1 -Product lua -Version 1.0.0-rc.1 -Target x86_64-pc-windows-msvc -Output ../packages
#>
[CmdletBinding()]
param(
	[Parameter(Mandatory = $true)]
	[ValidateSet('rust', 'lua')]
	[string] $Product,

	[Parameter(Mandatory = $true)]
	[string] $Version,

	[Parameter(Mandatory = $true)]
	[string] $Target,

	[Parameter(Mandatory = $true)]
	[string] $Output
)

# The error preference stays Continue for the native commands, which report progress on the error stream.
Set-StrictMode -Version Latest

function Assert-ExitCode([string] $Step) {
	if ($LASTEXITCODE -ne 0) {
		throw "$Step failed with exit code $LASTEXITCODE."
	}
}

$package = "stanza-$Product"
$program = if ($Product -eq 'rust') { 'stanza-rs' } else { 'stanza-lua' }
$windows = $Target -like '*-windows-*'
$file = if ($windows) { "$program.exe" } else { $program }

rustup target add $Target
Assert-ExitCode "Installing $Target"

cargo build --locked --release --package $package --bin $program --target $Target
Assert-ExitCode "Building $program"

$name = "$program-$Version-$Target"
$null = New-Item -ItemType Directory -Force -Path $Output -ErrorAction Stop
$work = Join-Path ([System.IO.Path]::GetTempPath()) ([guid]::NewGuid().ToString('N'))
$staging = Join-Path $work $name
$null = New-Item -ItemType Directory -Path $staging -ErrorAction Stop

try {
	$built = Join-Path "target/$Target/release" $file
	Copy-Item -LiteralPath $built, (Join-Path $PSScriptRoot '../../LICENSE') -Destination $staging -ErrorAction Stop

	# A cross-compiled program cannot run here, so only the target of the machine is tried.
	$machine = (rustc -vV | Select-String '^host: (.+)$').Matches[0].Groups[1].Value

	if ($machine -eq $Target -or $Target -eq $machine.Replace('-gnu', '-musl')) {
		$printed = & $built --version

		if ($printed -cne "$program $Version") {
			throw "$program prints '$printed' for --version, but the release is $Version."
		}
	}

	$crates = @(cargo tree --locked --package $package --edges normal --target $Target --prefix none --format '{p} | {l} | {r}')
	Assert-ExitCode 'Listing the crates'

	$metadata = cargo metadata --locked --format-version 1 --filter-platform $Target | ConvertFrom-Json
	Assert-ExitCode 'Reading the packages'

	$notices = & (Join-Path $PSScriptRoot 'Get-ThirdPartyNotices.ps1') -Crate $crates -Package $metadata.packages -Program $program
	[System.IO.File]::WriteAllText((Join-Path $staging 'THIRD-PARTY.txt'), $notices)

	# The toolchain ships the notices of its library, the C library of the musl targets included.
	$library = Join-Path (rustc --print sysroot) 'share/doc/rust/COPYRIGHT-library.html'
	Copy-Item -LiteralPath $library -Destination (Join-Path $staging 'RUST-LIBRARY.html') -ErrorAction Stop

	$directory = (Resolve-Path -LiteralPath $Output).ProviderPath

	if ($windows) {
		$archive = Join-Path $directory "$name.zip"
		Compress-Archive -LiteralPath $staging -DestinationPath $archive -Force -ErrorAction Stop
	}
	else {
		# tar keeps the executable bit.
		$archive = Join-Path $directory "$name.tar.gz"
		tar -czf $archive -C $work $name
		Assert-ExitCode 'Packing the archive'
	}

	$hash = (Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant()
	[System.IO.File]::WriteAllText("$archive.sha256", "$hash  $(Split-Path $archive -Leaf)`n")
}
finally {
	Remove-Item -LiteralPath $work -Recurse -Force
}

Write-Host "Packed $archive."
