# Builds VoidCrewAutoRecycle.dll next to this script.
#
# Usage:
#   .\build.ps1                          # auto-detects the Void Crew install via Steam
#   .\build.ps1 -GameDir "<path to Void Crew>"
#   $env:VOIDCREW_DIR = "<path>"; .\build.ps1
#
# Requirements:
#   - .NET SDK (provides the C# compiler)
#   - libs\BepInEx.dll and libs\0Harmony.dll  (copy them from BepInEx 5's BepInEx\core folder)
param(
    [string]$GameDir = $env:VOIDCREW_DIR
)
$ErrorActionPreference = 'Stop'

function Find-VoidCrew {
    $steamRoots = @()
    foreach ($key in 'HKCU:\Software\Valve\Steam', 'HKLM:\SOFTWARE\WOW6432Node\Valve\Steam', 'HKLM:\SOFTWARE\Valve\Steam') {
        $p = Get-ItemProperty $key -ErrorAction SilentlyContinue
        if ($p) { $steamRoots += @($p.SteamPath, $p.InstallPath) | Where-Object { $_ } }
    }
    $libraries = @()
    foreach ($root in ($steamRoots | Select-Object -Unique)) {
        $libraries += $root
        $vdf = Join-Path $root 'steamapps\libraryfolders.vdf'
        if (Test-Path $vdf) {
            foreach ($m in [regex]::Matches((Get-Content $vdf -Raw), '"path"\s+"([^"]+)"')) {
                $libraries += ($m.Groups[1].Value -replace '\\\\', '\')
            }
        }
    }
    foreach ($lib in ($libraries | Select-Object -Unique)) {
        $candidate = Join-Path $lib 'steamapps\common\Void Crew'
        if (Test-Path (Join-Path $candidate 'Void Crew_Data\Managed\Assembly-CSharp.dll')) { return $candidate }
    }
    return $null
}

if (-not $GameDir) { $GameDir = Find-VoidCrew }
if (-not $GameDir -or -not (Test-Path (Join-Path $GameDir 'Void Crew_Data\Managed\Assembly-CSharp.dll'))) {
    throw "Could not find Void Crew. Pass -GameDir '<path>' or set the VOIDCREW_DIR environment variable."
}
$managed = Join-Path $GameDir 'Void Crew_Data\Managed'
$libs = Join-Path $PSScriptRoot 'libs'
foreach ($f in 'BepInEx.dll', '0Harmony.dll') {
    if (-not (Test-Path (Join-Path $libs $f))) { throw "Missing $libs\$f - copy it from BepInEx 5's BepInEx\core folder." }
}

# Locate the C# compiler that ships with the .NET SDK
$dotnet = (Get-Command dotnet -ErrorAction Stop).Source
$sdkDir = Join-Path (Split-Path $dotnet) 'sdk'
$csc = Get-ChildItem $sdkDir -Recurse -Filter csc.dll -ErrorAction SilentlyContinue |
    Sort-Object FullName -Descending | Select-Object -First 1 -ExpandProperty FullName
if (-not $csc) { throw "Could not find csc.dll under $sdkDir. Is the .NET SDK installed?" }

$refs = @(
    "$managed\mscorlib.dll", "$managed\System.dll", "$managed\netstandard.dll", "$managed\System.Core.dll",
    "$managed\Assembly-CSharp.dll", "$managed\Assembly-CSharp-firstpass.dll", "$managed\ResourceAssets.dll",
    "$managed\UnityEngine.CoreModule.dll", "$managed\UnityEngine.UIElementsModule.dll", "$managed\UnityEngine.TextCoreFontEngineModule.dll", "$managed\UnityEngine.InputLegacyModule.dll", "$managed\UnityEngine.IMGUIModule.dll", "$managed\Newtonsoft.Json.dll", "$managed\UnityEngine.dll",
    "$managed\PhotonUnityNetworking.dll", "$managed\PhotonRealtime.dll",
    "$libs\BepInEx.dll", "$libs\0Harmony.dll", "$libs\VoidManager.dll"
) | Where-Object { Test-Path $_ } | ForEach-Object { "-r:$_" }

$out = Join-Path $PSScriptRoot 'VoidCrewAutoRecycle.dll'
& dotnet $csc -nostdlib -noconfig -target:library -out:"$out" -langversion:9 @refs (Get-ChildItem $PSScriptRoot -Filter *.cs | ForEach-Object FullName)
if ($LASTEXITCODE -ne 0) { throw "Build failed." }
Write-Host "Built $out"
