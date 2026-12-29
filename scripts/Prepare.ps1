# Restore packages only. Never builds, starts the app, or executes the checks.
[CmdletBinding()]
param([switch]$Practice, [string]$PackageDirectory)
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$settings = @{
    DOTNET_CLI_HOME = (Join-Path $root '.local/home')
    DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    DOTNET_NOLOGO = '1'
    DOTNET_CLI_WORKLOAD_UPDATE_NOTIFY_DISABLE = '1'
    DOTNET_GENERATE_ASPNET_CERTIFICATE = 'false'
    DOTNET_ADD_GLOBAL_TOOLS_TO_PATH = '0'
    NUGET_PACKAGES = (Join-Path $root '.local/packages')
}
$old = @{}
foreach ($name in $settings.Keys) {
    $old[$name] = [Environment]::GetEnvironmentVariable($name,'Process')
}
$source = Join-Path $root 'offline/packages'
if ($PackageDirectory) {
    $source = (Resolve-Path -LiteralPath $PackageDirectory).Path
    if (!(Test-Path -LiteralPath $source -PathType Container)) { throw 'Expected an approved package folder.' }
}
Push-Location $root
try {
    foreach ($name in $settings.Keys) {
        [Environment]::SetEnvironmentVariable($name,$settings[$name],'Process')
    }
    $cli = 'dotnet'
    $target = Join-Path $root 'AI-HUB-DJI.sln'
    $extra = @()
    if ($Practice) {
        Set-Location -LiteralPath (Join-Path $PSScriptRoot 'compat')
        $target = Join-Path $root 'AI-HUB-DJI.Core.slnf'
        $extra += '-p:HubOfflinePractice=true'
        Write-Host 'Practice only / SDK 9 / no desktop or SQLite'
    } else {
        $private = Join-Path $root '.dotnet/dotnet.exe'
        $userSdk = Join-Path $HOME '.dotnet/dotnet.exe'
        if (Test-Path -LiteralPath $private) { $cli = $private }
        elseif ((Test-Path -LiteralPath $userSdk) -and ((& $userSdk --list-sdks) -match '^10\.0\.')) { $cli = $userSdk }
        if (Test-Path -LiteralPath (Join-Path $root 'src/Hub.Desktop/packages.lock.json')) {
            $extra += '--locked-mode'
        }
    }
    & $cli --version
    if ($LASTEXITCODE -ne 0) { throw 'Requested SDK not found. See offline/README.md.' }
    & $cli restore $target --configfile (Join-Path $root 'NuGet.Config') --source $source --disable-parallel -m:1 @extra
    if ($LASTEXITCODE -ne 0) { throw 'Restore failed. Check package versions and transitive dependencies.' }
    Write-Host 'Restore complete. No app or tests started.'
} finally {
    Pop-Location
    foreach ($name in $settings.Keys) {
        [Environment]::SetEnvironmentVariable($name,$old[$name],'Process')
    }
}
