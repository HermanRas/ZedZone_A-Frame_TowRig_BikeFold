<#
  Builds both release flavours inside a .NET SDK Docker container (via WSL) and lays out:
    release\workshop\TowAndBike\        Steam Workshop upload folder (deploy logging OFF by default)
    release\github\TowAndBike-<ver>.zip GitHub release asset         (deploy logging ON by default)
  Usage (game may be running; nothing is installed):  powershell -ExecutionPolicy Bypass -File package.ps1
#>
$ErrorActionPreference = "Stop"
$proj = Split-Path -Parent $MyInvocation.MyCommand.Path
$game = (Resolve-Path (Join-Path $proj "..\..\..")).Path
$ver = ([xml](Get-Content (Join-Path $proj "TowAndBike.csproj"))).Project.PropertyGroup[0].Version
$wslGame = (wsl -e wslpath -a ($game -replace '\\', '/')).Trim()
$src = "/game/ZedModKit/src/TowAndBike"

function Build-Flavor($flavor) {
    $cmd = "dotnet build $src/TowAndBike.csproj -t:Rebuild -c Release -nologo -v q -p:GameRoot=/game/ " +
           "-p:Flavor=$flavor -p:OutputPath=$src/bin/$flavor/ -p:IntermediateOutputPath=$src/obj/$flavor/"
    wsl -e docker run --rm -v "${wslGame}:/game" -v towandbike-nuget:/root/.nuget mcr.microsoft.com/dotnet/sdk:8.0 bash -c $cmd | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "$flavor build failed" }
    Join-Path $proj "bin\$flavor\TowAndBike.dll"
}

$docs = "README.md", "CHANGELOG.md", "config.example.cfg", "LICENSE"
$rel = Join-Path $proj "release"
if (Test-Path $rel) { Remove-Item -Recurse -Force $rel }

# Steam Workshop folder (flat: the mod loader scans workshop items for DLLs)
$ws = Join-Path $rel "workshop\TowAndBike"
New-Item -ItemType Directory -Force $ws | Out-Null
Copy-Item (Build-Flavor "Workshop") $ws
foreach ($d in $docs) { Copy-Item (Join-Path $proj $d) $ws }

# GitHub release zip
$gh = Join-Path $rel "github\TowAndBike"
New-Item -ItemType Directory -Force $gh | Out-Null
Copy-Item (Build-Flavor "GitHub") $gh
foreach ($d in $docs) { Copy-Item (Join-Path $proj $d) $gh }
$zip = Join-Path $rel "github\TowAndBike-$ver.zip"
Compress-Archive -Path $gh -DestinationPath $zip -Force

Write-Host "Workshop folder -> $ws" -ForegroundColor Green
Write-Host "GitHub zip      -> $zip" -ForegroundColor Green
