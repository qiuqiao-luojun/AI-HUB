# Run on an approved Windows packaging machine, after the organization's review.
# Produces a staging directory only. No installation, no network, no auto-elevation.
[CmdletBinding()]
param(
    [Parameter(Mandatory)][ValidateSet('codex','claude-code','deepseek-harness','ollama','deepseek','qwen','llama','glm','custom')][string]$Id,
    [Parameter(Mandatory)][ValidatePattern('^[A-Za-z0-9][A-Za-z0-9._-]{0,46}[A-Za-z0-9]$')][string]$Version,
    [Parameter(Mandatory)][ValidateNotNullOrEmpty()][string]$Reviewer,
    [Parameter(Mandatory)][string]$Archive,
    [Parameter(Mandatory)][ValidatePattern('^[a-fA-F0-9]{64}$')][string]$ReviewedSha256,
    [Parameter(Mandatory)][string]$Destination
)
$ErrorActionPreference='Stop'
$Id=$Id.ToLowerInvariant()
$file=Get-Item -LiteralPath $Archive
if ($file.Extension -ne '.zip' -or $file.PSIsContainer) {throw 'Expected a reviewed ZIP.'}
if ([string]::IsNullOrWhiteSpace($Reviewer) -or $Reviewer.Length -gt 100) {throw 'Reviewer required.'}
if ((Get-FileHash -LiteralPath $file.FullName -Algorithm SHA256).Hash -ne $ReviewedSha256) {throw 'Hash mismatch.'}
$entries=@{'codex'='codex.exe';'claude-code'='claude.exe';'deepseek-harness'='deepseek.exe';'ollama'='ollama.exe'}
$required=if ($entries.ContainsKey($Id)) { @($entries[$Id]) } else { @('llama-server.exe','model.gguf') }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$zip=[IO.Compression.ZipFile]::OpenRead($file.FullName)
try {
    foreach($name in $required){if(!$zip.GetEntry($name)){throw "Missing root file $name"}}
    if ($zip.GetEntry('Start-Local.cmd')) {throw 'Reserved name Start-Local.cmd.'}
    foreach($item in $zip.Entries) {
        if ($item.FullName -match '(^[\\/]|(^|[\\/])\.\.([\\/]|$)|:)'){throw 'Unexpected archive path.'}
    }
} finally { $zip.Dispose() }
if (Test-Path -LiteralPath $Destination){throw 'Choose a new, empty staging directory.'}
$out=(New-Item -ItemType Directory -Path $Destination).FullName
$path=Join-Path $out "$Id.zip"
Copy-Item -LiteralPath $file.FullName -Destination $path
$copied=(Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash
if($copied -ne $ReviewedSha256){throw 'Staged copy did not match. Do not publish.'}
@{Id=$Id;Version=$Version;Reviewer=$Reviewer;Sha256=$copied;Platform='win-x64'} | ConvertTo-Json |
    Set-Content -LiteralPath (Join-Path $out "$Id.json") -Encoding UTF8
Write-Host "Staged at $out. IT must publish both files to the protected Approved directory."
