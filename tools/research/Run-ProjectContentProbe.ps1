param(
    [Parameter(Mandatory=$true)] [string]$Project,
    [switch]$WithoutStandaloneXr,
    [string]$Root = (Resolve-Path "$PSScriptRoot/../..").Path,
    [string]$Unity = 'C:/Program Files/Unity/Hub/Editor/6000.4.1f1/Editor/Unity.exe'
)
$ErrorActionPreference = 'Stop'
$projectPath = (Resolve-Path -LiteralPath $Project).Path
$rootPath = (Resolve-Path -LiteralPath $Root).Path
if ($projectPath -eq $rootPath -or !(Test-Path -LiteralPath (Join-Path $projectPath 'ProjectSettings/ProjectVersion.txt'))) {
    throw 'Specify an isolated copy of the AeroTrain Unity project.'
}
$logs = Join-Path $rootPath 'Logs/Phase11ContentProbe'
$method = 'ProjectContentProbe.EmptyScene'
if ($WithoutStandaloneXr) {
    $logs = Join-Path $logs 'WithoutStandaloneXr'
    $method = 'ProjectContentProbe.EmptySceneWithoutStandaloneXr'
}
$emptyExecutable = Join-Path $logs 'Empty/Empty.exe'
New-Item -ItemType Directory -Force (Split-Path $emptyExecutable) | Out-Null
$script = Join-Path $projectPath 'Assets/_AeroTrain/Editor/ProjectContentProbe.cs'
if (Test-Path -LiteralPath $script) { throw 'The temporary probe script already exists.' }
$fullExecutable = (Resolve-Path -LiteralPath (Join-Path $rootPath 'Builds/Phase11/AeroTrainVR.exe')).Path
try {
    Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'ProjectContentProbe.cs.txt') -Destination $script
    $env:AEROTRAIN_PROBE_OUTPUT = $emptyExecutable
    $buildLog = Join-Path $logs 'build.log'
    $process = Start-Process $Unity -ArgumentList @('-projectPath', ('"' + $projectPath + '"'),
        '-batchmode', '-quit', '-buildTarget', 'Win64', '-executeMethod', $method,
        '-logFile', ('"' + $buildLog + '"')) -Wait -PassThru
    if ($process.ExitCode -ne 0) { throw "Probe build exit $($process.ExitCode)" }
}
finally {
    foreach ($path in $script, "$script.meta") {
        if (Test-Path -LiteralPath $path) { Remove-Item -LiteralPath $path }
    }
}
foreach ($kind in 'full', 'empty') {
    $exe = if ($kind -eq 'full') { $fullExecutable } else { $emptyExecutable }
    $playerLog = Join-Path $logs "$kind.log"
    $process = Start-Process $exe -WorkingDirectory (Split-Path $exe) -WindowStyle Hidden -ArgumentList @(
        '--desktop', '-batchmode', '-nographics', '-logFile', ('"' + $playerLog + '"')
    ) -PassThru
    if (!$process.WaitForExit(7500)) { Stop-Process -Id $process.Id }
}
