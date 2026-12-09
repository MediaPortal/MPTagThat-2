param(
    [string]$Version = "10.0.15"
)

$ErrorActionPreference = "Stop"

$url = "https://builds.dotnet.microsoft.com/dotnet/WindowsDesktop/$Version/windowsdesktop-runtime-$Version-win-x64.exe"
$target = Join-Path $PSScriptRoot "MPTagThat.Installer.Bundle\redist\windowsdesktop-runtime-$Version-win-x64.exe"

New-Item -ItemType Directory -Force -Path (Split-Path $target) | Out-Null
Write-Host "Downloading .NET Desktop Runtime $Version from $url"
Invoke-WebRequest -Uri $url -OutFile $target
Write-Host "Saved to $target"
