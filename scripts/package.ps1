param([ValidatePattern('^\d+\.\d+\.\d+(-[a-zA-Z0-9.-]+)?$')][string]$Version='0.9.0-beta.1')
$ErrorActionPreference='Stop'
$root=Split-Path $PSScriptRoot -Parent
if (!(Test-Path "$root/build/full-build.ok")) { throw 'Run scripts/build.ps1 -GameDir <path> first.' }
$dist=Join-Path $root 'dist'
$name="AliyaPet-$Version-win-x64"
$zip=Join-Path $dist "$name.zip"
if (Test-Path $zip) { throw "Release exists: $zip. Choose a new -Version." }
$work=Join-Path ([IO.Path]::GetTempPath()) ("aliya-dist-"+[guid]::NewGuid())
$stage=Join-Path $work 'package'
$check=Join-Path $work 'verify'
$files=@(
    'BepInEx/plugins/AliyaPet.dll','BepInEx/plugins/AliyaProgress.dll',
    'AliyaPet/AliyaPet.exe','AliyaPet/Pet.xaml','AliyaPet/dialogue.zh-CN.json','AliyaPet/README.md'
)
foreach ($pose in 'alert blink drag end event float idle message patComfort patHappy patPlay patShy patSleep radio reply sit sleep tense'.Split(' ')) {
    $files+="AliyaPet/skins/Aliya/$pose.png"
}
foreach ($preview in 'preview','touch-preview','progress-preview','ui-preview') {
    $files+="AliyaPet/art/$preview.png"
}
try {
    foreach ($file in $files) {
        $dest=Join-Path $stage $file
        [IO.Directory]::CreateDirectory((Split-Path $dest -Parent)) | Out-Null
        Copy-Item -LiteralPath (Join-Path "$root/build" $file) -Destination $dest
    }
    Copy-Item "$root/docs/INSTALL.txt","$root/LICENSE" $stage
    $tmp=Join-Path $work "$name.zip"
    Compress-Archive -Path "$stage/*" -DestinationPath $tmp
    Expand-Archive -LiteralPath $tmp -DestinationPath $check
    foreach ($file in ($files+'INSTALL.txt'+'LICENSE')) {
        if ((Get-FileHash (Join-Path $stage $file)).Hash -ne (Get-FileHash (Join-Path $check $file)).Hash) {
            throw "Archive verification failed: $file"
        }
    }
    $test=Start-Process (Join-Path $check 'AliyaPet/AliyaPet.exe') -ArgumentList '--test' -Wait -PassThru
    if ($test.ExitCode) { throw "Pet self-test failed: $($test.ExitCode)" }
    [IO.Directory]::CreateDirectory($dist) | Out-Null
    Move-Item $tmp $zip
    $sha=(Get-FileHash $zip -Algorithm SHA256).Hash.ToLowerInvariant()
    "$sha  $name.zip" | Set-Content "$zip.sha256" -Encoding ascii
    Get-Item $zip | Select-Object FullName,Length
} finally {
    if (Test-Path $work) { Remove-Item -LiteralPath $work -Recurse -Force }
}
