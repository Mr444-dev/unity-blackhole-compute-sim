param(
  [Parameter(Mandatory)][string]$Player,
  [Parameter(Mandatory)][string]$CaptureDirectory,
  [switch]$Windowed
)
$ErrorActionPreference = 'Stop'
$playerPath = (Resolve-Path -LiteralPath $Player).Path
$source = Join-Path $CaptureDirectory 'gpu12-ticks.csv'
$mode = if ($Windowed) { 'window' } else { 'batch' }
$id = "$mode-$(Get-Date -Format yyyyMMdd-HHmmss-fff)"
$log = Join-Path $env:TEMP "$id.log"
$options = "-kerr -gpuKerr -force-d3d12 -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -logFile ""$log"""
if (!$Windowed) { $options += ' -batchmode' }
$start = [DateTime]::UtcNow
$process = Start-Process -FilePath $playerPath -ArgumentList $options -WindowStyle Hidden -PassThru -Wait
if ($process.ExitCode -ne 0 -or !(Select-String -Quiet 'GPU queries saved' $log) -or
    (Get-Item -LiteralPath $source).LastWriteTimeUtc -lt $start) { throw "No fresh capture. Check $log" }
Copy-Item -LiteralPath $source -Destination "$id.csv"
python -B "$PSScriptRoot/spikes.py" "$id.csv"
if ($LASTEXITCODE) { throw 'Invalid GPU timestamps' }
