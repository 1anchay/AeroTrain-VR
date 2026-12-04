
param(
    [Parameter(Mandatory)][ValidateSet('URP','HDRP')][string]$Pipeline,
    [switch]$Run
)
$ErrorActionPreference='Stop'
$root=(Resolve-Path "$PSScriptRoot/../..").Path
Set-Location $root
$unity='C:/Program Files/Unity/Hub/Editor/6000.4.1f1/Editor/Unity.exe'
$logs=(New-Item -ItemType Directory -Force 'Logs/Phase141').FullName
$project=(New-Item -ItemType Directory -Force "$logs/$Pipeline").FullName
$player=(New-Item -ItemType Directory -Force "$logs/BenchmarkPlayers/$Pipeline").FullName
$exe=Join-Path $player 'PhotorealisticBenchmark.exe'
if($Run) {
    $p=Start-Process $exe -WorkingDirectory $player -ArgumentList @('-screen-fullscreen','0','-screen-width','1600','-screen-height','900',
        '-logFile',"$logs/bench-$Pipeline-player.log") -PassThru
    if(!$p.WaitForExit(90000)){Stop-Process -Id $p.Id; throw "$Pipeline Player timed out"}
    if($p.ExitCode -ne 0){throw "$Pipeline Player exit $($p.ExitCode)"}
    return
}
if($Pipeline -eq 'HDRP'){
    if(!(Test-Path "$project/ProjectSettings/GraphicsSettings.asset")){
        $template='C:/Program Files/Unity/Hub/Editor/6000.4.1f1/Editor/Data/Resources/PackageManager/ProjectTemplates/com.unity.template.3d-high-end-17.0.7.tgz'
        tar -xf $template -C $project --strip-components 2 package/ProjectData~/Assets package/ProjectData~/Packages package/ProjectData~/ProjectSettings
        if($LASTEXITCODE -ne 0){throw "Could not extract HDRP template"}
    }
    $m=@{dependencies=@{'com.unity.render-pipelines.high-definition'='17.4.0';'com.unity.ugui'='2.0.0';'com.unity.xr.openxr'='1.16.1';
        'com.unity.modules.screencapture'='1.0.0';'com.unity.modules.imageconversion'='1.0.0';'com.unity.inputsystem'='1.19.0'}}
    $m | ConvertTo-Json -Depth 10 | Set-Content -Encoding utf8 "$project/Packages/manifest.json"
    Copy-Item ProjectSettings/ProjectVersion.txt "$project/ProjectSettings/ProjectVersion.txt" -Force
}else{
    foreach($part in 'Packages','ProjectSettings'){
        $where=(New-Item -ItemType Directory -Force "$project/$part").FullName
        Copy-Item "$part/*" $where -Recurse -Force
    }
    $where=(New-Item -ItemType Directory -Force "$project/Assets/Settings").FullName
    Copy-Item 'Assets/Settings/*' $where -Recurse -Force
}
$source=(New-Item -ItemType Directory -Force "$project/Assets/ComparisonSources").FullName
foreach($id in 'asphalt_track','concrete_floor_02','rusty_metal_04','concrete_road_barrier','industrial_storage_cart','wooden_crate_01','plastic_crate_02','metal_tool_chest'){
    $from=if($id -in @('asphalt_track','concrete_floor_02')){"Assets/_AeroTrain/Art/Phase14/$id"}else{"Assets/_AeroTrain/Art/Phase141/$id"}
    $to=(New-Item -ItemType Directory -Force "$source/$id").FullName
    Copy-Item "$from/*" $to -Force
}
Copy-Item 'Assets/_AeroTrain/Settings/Resources/WorldKit/open-hangar-shell.asset*' $source -Force
Copy-Item 'Assets/_AeroTrain/Art/PolyHaven/kloofendal_48d_partly_cloudy_puresky_2k.hdr*' $source -Force
$editor=(New-Item -ItemType Directory -Force "$project/Assets/Editor").FullName
Copy-Item "$PSScriptRoot/Phase141BenchmarkRuntime.cs" "$project/Assets" -Force
Copy-Item "$PSScriptRoot/Phase141BenchmarkBuilder.cs" $editor -Force
$env:AEROTRAIN_BENCH_EXE=$exe
$argsUnity=@('-projectPath',$project,'-batchmode','-quit','-buildTarget','Win64','-executeMethod','Phase141BenchmarkBuilder.Build',
    '-logFile',"$logs/bench-$Pipeline-build.log")
$p=Start-Process $unity -WindowStyle Hidden -ArgumentList $argsUnity -PassThru -Wait
if($p.ExitCode -ne 0){throw "$Pipeline build exit $($p.ExitCode)"}
