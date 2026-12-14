#requires -Version 7.0
param(
    [string]$GameDir = $env:ALIYA_GAME_DIR,
    [switch]$DesktopOnly
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$out = Join-Path $root 'build'
$pet = Join-Path $out 'AliyaPet'
$plugins = Join-Path $out 'BepInEx/plugins'
$fx = Join-Path $env:windir 'Microsoft.NET/Framework64/v4.0.30319'
$csc = Join-Path $fx 'csc.exe'
if (!(Test-Path $csc)) { throw 'Install .NET Framework 4.8 on Windows x64.' }
if (!$DesktopOnly) {
    if (!$GameDir) { throw 'Pass -GameDir or use -DesktopOnly.' }
    $managed = Join-Path $GameDir 'Aliya_Data/Managed'
    $core = Join-Path $GameDir 'BepInEx/core'
    foreach ($file in "$managed/Assembly-CSharp.dll","$core/BepInEx.dll","$core/0Harmony.dll") {
        if (!(Test-Path -LiteralPath $file)) { throw "Missing dependency: $file" }
    }
}

function Compile([string]$Target, [string]$Output, [string[]]$References, [string[]]$Sources) {
    $flags = @('/nologo','/codepage:65001','/optimize+',"/target:$Target","/out:$([IO.Path]::GetFullPath($Output))")
    if ($Target -eq 'library') { $flags += '/nostdlib','/noconfig' }
    $flags += $References | ForEach-Object { "/r:$((Get-Item -LiteralPath $_).FullName)" }
    $Sources = (Get-Item -LiteralPath $Sources).FullName
    & $csc @flags @Sources
    if ($LASTEXITCODE) { throw "Failed to build $Output" }
}

New-Item -ItemType Directory -Force $pet | Out-Null
Remove-Item "$out/full-build.ok" -ErrorAction SilentlyContinue
$desktop = Join-Path $root 'src/Desktop'
$refs = @("$fx/System.Web.Extensions.dll","$fx/System.Xaml.dll")
$refs += 'PresentationFramework','PresentationCore','WindowsBase' | ForEach-Object { "$fx/WPF/$_.dll" }
Compile winexe "$pet/AliyaPet.exe" $refs (Get-ChildItem "$desktop/*.cs").FullName
Copy-Item "$desktop/Pet.xaml","$root/assets/dialogue.zh-CN.json","$root/docs/README.md" $pet -Force
Copy-Item "$root/assets/skins","$root/docs/art" $pet -Recurse -Force
if (!$DesktopOnly) {
    New-Item -ItemType Directory -Force $plugins | Out-Null
    $common = @("$core/BepInEx.dll")
    $common += 'mscorlib','System','System.Core','netstandard','UnityEngine','UnityEngine.CoreModule' |
        ForEach-Object { "$managed/$_.dll" }
    $live = 'UnityEngine.UIElementsModule','Assembly-CSharp','Newtonsoft.Json' | ForEach-Object { "$managed/$_.dll" }
    Compile library "$plugins/AliyaPet.dll" ($common + "$core/0Harmony.dll") "$root/src/Plugins/Bridge.cs"
    Compile library "$plugins/AliyaProgress.dll" ($common + $live) "$root/src/Plugins/Live.cs"
}
$test = Start-Process "$pet/AliyaPet.exe" -ArgumentList '--test' -Wait -PassThru
if ($test.ExitCode) { throw "Desktop self-test failed: $($test.ExitCode)" }
if (!$DesktopOnly) { New-Item -ItemType File "$out/full-build.ok" -Force | Out-Null }
Write-Host "Build and desktop self-test passed: $out"
