# Builds the installer: publishes the launcher as one self-contained exe, then compiles the Inno Setup script.
# Output: <repo>\dist\KH-DarkRoad-Setup-v<version>.exe
# Build from the repository (its Translation folder holds only the German texts), not from a working copy with original texts.
param([string]$Iscc = "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe")
$ErrorActionPreference = 'Stop'
$inst = Join-Path $PSScriptRoot 'Installer'
$bin = Join-Path $inst 'bin'
if (Get-ChildItem (Join-Path $PSScriptRoot '..\Translation') -Recurse -Filter *.json | Select-String -Pattern '"en"\s*:' -List | Select-Object -First 1) {
    throw 'Translation contains original ("en") texts - build from the repository (make-repo.ps1) instead.'
}
dotnet publish (Join-Path $PSScriptRoot 'Launcher\Launcher.csproj') -c Release -r win-x64 --self-contained `
    -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true -p:DebugType=none -o $bin
if ($LASTEXITCODE) { throw 'publish failed' }
& $Iscc "/DSrcExe=$bin\KH DarkRoad.exe" (Join-Path $inst 'KH-DarkRoad-Setup.iss')
if ($LASTEXITCODE) { throw 'ISCC failed' }
Get-ChildItem (Join-Path $PSScriptRoot '..\dist') | ForEach-Object { '{0,12:N0} {1}' -f $_.Length, $_.FullName }