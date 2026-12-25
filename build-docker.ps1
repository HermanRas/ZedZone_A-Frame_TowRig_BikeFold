<#
  Builds TowAndBike.dll inside a .NET SDK Docker container (via WSL) and installs it to Mods\TowAndBike\.
  Usage (game must be closed):  powershell -ExecutionPolicy Bypass -File build-docker.ps1
#>
$ErrorActionPreference = "Stop"
$proj = Split-Path -Parent $MyInvocation.MyCommand.Path
$game = (Resolve-Path (Join-Path $proj "..\..\..")).Path

if (Get-Process ZEDZONE -ErrorAction SilentlyContinue) { Write-Host "Close ZED ZONE first (DLL is locked)." -ForegroundColor Yellow; exit 1 }

$wslGame = (wsl -e wslpath -a ($game -replace '\\', '/')).Trim()
$cmd = "dotnet build /game/ZedModKit/src/TowAndBike/TowAndBike.csproj -c Release -nologo -v q -p:GameRoot=/game/"
wsl -e docker run --rm -v "${wslGame}:/game" -v towandbike-nuget:/root/.nuget mcr.microsoft.com/dotnet/sdk:8.0 bash -c $cmd
if ($LASTEXITCODE -ne 0) { throw "build failed" }

$dll = Join-Path $proj "bin\TowAndBike.dll"
$dest = Join-Path $game "Mods\TowAndBike"
New-Item -ItemType Directory -Force $dest | Out-Null
Copy-Item $dll $dest -Force
Write-Host "Installed -> $dest\TowAndBike.dll" -ForegroundColor Green
