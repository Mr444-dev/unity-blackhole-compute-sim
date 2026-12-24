param([string]$player)
$ErrorActionPreference='Stop'
$process=Start-Process -FilePath $player -WindowStyle Hidden -ArgumentList "-kerr -measureKerr -screen-fullscreen 0 -screen-width 1920 -screen-height 1080 -force-d3d12 -logFile gpu-run.log" -PassThru
$filter="Name LIKE 'pid_$($process.Id)[_]%'"
$rows=while(!$process.HasExited){
    Get-CimInstance Win32_PerfRawData_GPUPerformanceCounters_GPUEngine -Filter $filter |
        Where-Object RunningTime -gt 0 |
        Select-Object @{n='Engine';e={($_.Name -split "_eng_")[-1]}},RunningTime,Timestamp_Sys100NS
    Start-Sleep -Milliseconds 400
}
$rows | Export-Csv engines.csv
