# Windows x64. Use an approved official SDK archive and an independently verified digest.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Archive,
    [Parameter(Mandatory)][ValidatePattern('^[0-9a-fA-F]{128}$')][string]$Sha512
)
$ErrorActionPreference='Stop'
$file=Get-Item -LiteralPath $Archive
if ($file.Name -notmatch '^dotnet-sdk-10\.0\.\d+-win-x64\.zip$') { throw 'Expected an official .NET 10 Windows x64 SDK zip.' }
if ((Get-FileHash -LiteralPath $file.FullName -Algorithm SHA512).Hash -ne $Sha512) { throw 'Digest mismatch.' }
$root=Split-Path -Parent $PSScriptRoot
$destination=Join-Path $root '.dotnet'
if (Test-Path -LiteralPath $destination) { throw 'A local SDK already exists. No changes made.' }
Expand-Archive -LiteralPath $file.FullName -DestinationPath $destination
if (!(Test-Path -LiteralPath (Join-Path $destination 'dotnet.exe'))) { throw 'Incomplete SDK archive.' }
Write-Host 'SDK prepared locally. No changes to system PATH.'
