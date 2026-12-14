param(
 [ValidateSet('Empty','Input','XR','Packages')] [string[]]$Stages = @('Empty','Input','XR','Packages'),
 [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.4.1f1/Editor/Unity.exe',
 [switch]$LeaveInputRunning
)
$ErrorActionPreference='Stop'
$repo=(Resolve-Path "$PSScriptRoot/../..").Path
$root=Join-Path $repo ("Logs/Phase10/Probe-"+[guid]::NewGuid().ToString('N'))
$project=Join-Path $root 'Project'
New-Item -ItemType Directory -Force "$project/Assets/Editor","$project/Packages","$project/ProjectSettings" | Out-Null
Copy-Item "$repo/ProjectSettings/ProjectVersion.txt" "$project/ProjectSettings"
Copy-Item "$PSScriptRoot/PlayerProbeEditor.cs.txt" "$project/Assets/Editor/PlayerProbeEditor.cs"
$manifest=Get-Content "$repo/Packages/manifest.json" -Raw | ConvertFrom-Json -AsHashtable
foreach($stage in $Stages){
 $dependencies=[ordered]@{}
 if($stage -ne 'Empty'){
  $dependencies['com.unity.inputsystem']=$manifest.dependencies['com.unity.inputsystem']
  Copy-Item "$PSScriptRoot/DeviceProbe.cs.txt" "$project/Assets/DeviceProbe.cs" -Force
 } elseif(Test-Path "$project/Assets/DeviceProbe.cs"){
  Remove-Item -LiteralPath "$project/Assets/DeviceProbe.cs"
 }
 if($stage -in 'XR','Packages'){
  foreach($id in 'com.unity.xr.management','com.unity.xr.openxr','com.unity.xr.interaction.toolkit'){
   $dependencies[$id]=$manifest.dependencies[$id]
  }
 }
 if($stage -eq 'Packages'){
  $dependencies=$manifest.dependencies
  Copy-Item "$repo/Packages/packages-lock.json" "$project/Packages/packages-lock.json" -Force
  Copy-Item "$repo/ProjectSettings/GraphicsSettings.asset","$repo/ProjectSettings/QualitySettings.asset" "$project/ProjectSettings" -Force
  Copy-Item "$repo/Assets/Settings" "$project/Assets/Settings" -Recurse -Force
  Copy-Item "$repo/Assets/Settings.meta" "$project/Assets" -Force
 }
 $config=@{dependencies=$dependencies} | ConvertTo-Json -Depth 4
 [IO.File]::WriteAllText("$project/Packages/manifest.json",$config)
 [IO.File]::WriteAllText("$root/$stage-manifest.json",$config)
 New-Item -ItemType Directory -Force "$root/$stage" | Out-Null
 $env:AEROTRAIN_PROBE_OUTPUT="$root/$stage/Probe.exe"
 $p=Start-Process $Unity -ArgumentList @('-batchmode','-quit','-projectPath',('"' + $project + '"'),
  '-executeMethod','PlayerProbeEditor.Build','-logFile',('"' + "$root/$stage-build.log" + '"')) -WindowStyle Hidden -Wait -PassThru
 if($p.ExitCode -ne 0 -and (Select-String -Quiet -Path "$root/$stage-build.log" -Pattern 'OpenXR Settings found in project but not yet loaded|script class layout is incompatible')){
  $p=Start-Process $Unity -ArgumentList @('-batchmode','-quit','-projectPath',('"' + $project + '"'),
   '-executeMethod','PlayerProbeEditor.Build','-logFile',('"' + "$root/$stage-build-retry.log" + '"')) -WindowStyle Hidden -Wait -PassThru
 }
 if($p.ExitCode -ne 0){throw "Probe build failed at $stage, see $root"}
 $p=Start-Process "$root/$stage/Probe.exe" -ArgumentList @('-screen-fullscreen','0','-screen-width','640','-screen-height','420',
  '-logFile',('"' + "$root/$stage-player.log" + '"')) -PassThru
 if($LeaveInputRunning -and $stage -eq 'Input'){ "$stage player open pid $($p.Id)"; continue }
 Start-Sleep -Seconds 4
 if(!$p.HasExited){$null=$p.CloseMainWindow();if(!$p.WaitForExit(6000)){Stop-Process -Id $p.Id}}
 "$stage warning: $([bool](Select-String -Quiet -Path "$root/$stage-player.log" -Pattern 'referenced script'))"
}
$root
