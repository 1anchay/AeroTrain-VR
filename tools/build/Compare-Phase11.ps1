param(
    [string]$Project = (Resolve-Path "$PSScriptRoot/../..").Path,
    [string]$Logs = (Join-Path $Project 'Logs/Phase11Benchmarks')
)
$ErrorActionPreference = 'Stop'
$report = Join-Path $env:USERPROFILE 'AppData/LocalLow/DefaultCompany/AeroTrain-VR/QA/desktop-flight-practice.json'
New-Item -ItemType Directory -Force -Path $Logs | Out-Null
$Logs = (Resolve-Path $Logs).Path
for ($n = 1; $n -le 5; $n++) {
    $phases = if ($n % 2) { 'Phase10', 'Phase11' } else { 'Phase11', 'Phase10' }
    foreach ($phase in $phases) {
        $exe = (Resolve-Path (Join-Path $Project "Builds/$phase/AeroTrainVR.exe")).Path
        $started = [DateTime]::UtcNow
        $playerLog = Join-Path $Logs "$phase-$n.log"
        $process = Start-Process $exe -WorkingDirectory (Split-Path $exe) -ArgumentList @(
            '--desktop', '--qa', '--benchmark-practice', '-screen-fullscreen', '0',
            '-screen-width', '1600', '-screen-height', '900', '-logFile', ('"' + $playerLog + '"')
        ) -PassThru
        if (!$process.WaitForExit(60000)) {
            Stop-Process -Id $process.Id
            throw "Benchmark timed out for $phase, iteration $n"
        }
        if ($process.ExitCode -ne 0 -or !(Test-Path -LiteralPath $report) -or
            (Get-Item -LiteralPath $report).LastWriteTimeUtc -lt $started) {
            throw "Benchmark produced no fresh report for $phase, iteration $n"
        }
        Copy-Item -LiteralPath $report -Destination (Join-Path $Logs "$phase-$n.json") -Force
    }
}
