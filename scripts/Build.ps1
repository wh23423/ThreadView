#requires -Version 7.2
param([string]$Makensis='makensis.exe',[switch]$Sign)
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
[xml]$xml=Get-Content "$root/src/ThreadView.csproj" -Raw
$version=$xml.Project.PropertyGroup.Version
if($version -notmatch '^\d+\.\d+\.\d+$'){throw 'Invalid version'}
dotnet publish "$root/src/ThreadView.csproj" -c Release -r win-x64 --self-contained true -o "$root/dist/app"
if($LASTEXITCODE){throw 'Publish failed'}
& $Makensis /V2 /INPUTCHARSET UTF8 "/DVERSION=$version" "$root/installer/ThreadView.nsi"
if($LASTEXITCODE){throw 'Setup failed'}
$setup="$root/dist/ThreadView-Setup-$version.exe"
if($Sign){& "$PSScriptRoot/Sign.ps1" -Installer $setup}
$hash=(Get-FileHash $setup -Algorithm SHA256).Hash.ToLowerInvariant()
"$hash  ThreadView-Setup-$version.exe" | Set-Content "$setup.sha256" -Encoding ascii
Get-Item $setup
