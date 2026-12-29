# Run only on an approved packaging machine with .NET 10 and an approved NuGet feed.
[CmdletBinding()]
param([Parameter(Mandatory)][string]$Source)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
if (Test-Path -LiteralPath $Source -PathType Container) {
    $Source = (Resolve-Path -LiteralPath $Source).Path
} else {
    $address = [Uri]$Source
    if (!$address.IsAbsoluteUri -or $address.Scheme -ne 'https' -or $address.UserInfo -or $address.Query -or $address.Fragment) {
        throw 'Use an approved package directory or HTTPS feed without embedded credentials.'
    }
}
$slot = Join-Path $root ('.local/export-' + [guid]::NewGuid().ToString('N'))
$cache = Join-Path $slot 'cache'
$feed = Join-Path $slot 'packages'
New-Item -ItemType Directory -Path $feed | Out-Null
Push-Location $root
try {
    $cli = 'dotnet'
    if (Test-Path ./.dotnet/dotnet.exe) { $cli = (Resolve-Path ./.dotnet/dotnet.exe).Path }
    $options = @()
    if (Test-Path src/Hub.Desktop/packages.lock.json) { $options += '--locked-mode' }
    & $cli restore AI-HUB-DJI.sln --source $Source --configfile NuGet.Config --packages $cache --no-http-cache --force -m:1 @options
    if ($LASTEXITCODE -ne 0) { throw 'No complete dependency set.' }
    $packages = @(Get-ChildItem -LiteralPath $cache -Recurse -File -Filter '*.nupkg')
    if ($packages.Count -lt 4) { throw 'Incomplete cache.' }
    foreach ($package in $packages) {
        Copy-Item -LiteralPath $package.FullName -Destination $feed
    }
    Get-ChildItem -LiteralPath $feed -File | Sort-Object Name | ForEach-Object {
        '{0}  {1}' -f (Get-FileHash -LiteralPath $_.FullName -Algorithm SHA256).Hash,$_.Name
    } | Set-Content -Path (Join-Path $slot 'SHA256SUMS.txt') -Encoding ascii
    Write-Host "Review before transfer: $feed"
    Write-Host 'Review the lock files in the packaging copy too.'
} finally { Pop-Location }
