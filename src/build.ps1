$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$csc = (Get-ChildItem "$env:ProgramFiles\dotnet\sdk\*\Roslyn\bincore\csc.dll" | Sort-Object FullName -Descending | Select-Object -First 1).FullName
$lib = "$([Environment]::GetFolderPath('ProgramFilesX86'))\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8"
$refs = 'mscorlib','System','System.Core','System.Xml','System.Web.Extensions','System.Net.Http','System.IO.Compression','System.IO.Compression.FileSystem','System.Security','System.Xaml','PresentationCore','PresentationFramework','WindowsBase','System.Drawing' | ForEach-Object { "/r:$lib\$_.dll" }
$opts=@('/nologo','/nostdlib','/langversion:latest','/codepage:65001','/optimize+','/platform:x64','/deterministic','/target:winexe','/out:AI-HUB-DJI.exe','/win32manifest:app.manifest')
if(Test-Path app.ico){$opts+='/win32icon:app.ico'}
dotnet $csc @opts @refs *.cs
if($LASTEXITCODE){throw 'Compile failed'}
