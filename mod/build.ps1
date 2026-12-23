# Builds the plugin on Windows. Needs the .NET SDK 8 or newer.
param(
    [string]$Puck = "E:\Steam\steamapps\common\Puck",
    [string]$GameBuild = "1692"
)
$ErrorActionPreference = "Stop"
$managed = Join-Path $Puck "Puck_Data\Managed"
if (-not (Test-Path (Join-Path $managed "Puck.dll"))) { throw "Puck.dll not found in $managed. Use -Puck to give your Puck folder." }
$out = Join-Path $PSScriptRoot "..\build\PuckRelay\B$GameBuild"
$temp = Join-Path $PSScriptRoot "..\build\temp"

dotnet build (Join-Path $PSScriptRoot "PuckRelay.csproj") -c Release "-p:Managed=$managed" -o $temp
if ($LASTEXITCODE -ne 0) { throw "Build failed." }

New-Item -ItemType Directory -Force $out | Out-Null
Copy-Item (Join-Path $temp "RelayPatched.dll") $out -Force
Write-Host "Built $((Resolve-Path $out).Path)\RelayPatched.dll"
