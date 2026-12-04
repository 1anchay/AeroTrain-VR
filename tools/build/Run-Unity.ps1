param(
    [ValidateSet('EditMode','PlayMode','Windows')] [string]$Task,
    [string]$Project = (Resolve-Path "$PSScriptRoot/../..").Path,
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.4.1f1/Editor/Unity.exe',
    [string]$Output = (Join-Path $Project 'Builds/Phase10/AeroTrainVR.exe'),
    [string]$Revision
)
$ErrorActionPreference = 'Stop'
$root = (Resolve-Path $Project).Path
$logs = Join-Path $root 'Logs/Phase10'
New-Item -ItemType Directory -Force $logs | Out-Null
if ($Task -eq 'PlayMode') { New-Item -ItemType Directory -Force (Join-Path $root 'Logs/Phase10Screenshots') | Out-Null }
$argsList = @('-projectPath', ('"' + $root + '"'), '-logFile', ('"' + (Join-Path $logs "$Task.log") + '"'))
if ($Task -eq 'Windows') {
    if (!$Revision) { $Revision = (git -C $root rev-parse HEAD).Trim() }
    $env:AEROTRAIN_BUILD_REVISION = $Revision
    $env:AEROTRAIN_BUILD_OUTPUT = $Output
    $argsList += @('-batchmode','-quit','-buildTarget','Win64','-executeMethod','AeroTrain.Editor.ResearchBuild.Windows')
} else {
    if ($Task -eq 'EditMode') { $argsList += '-batchmode' }
    $argsList += @('-runTests','-testPlatform',$Task,'-testResults',('"' + (Join-Path $logs "$Task.xml") + '"'))
}
$process = Start-Process $Unity -ArgumentList $argsList -Wait -PassThru
exit $process.ExitCode
