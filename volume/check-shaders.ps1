$ErrorActionPreference = 'Stop'
$fxc = Get-ChildItem "${env:ProgramFiles(x86)}/Windows Kits/10/bin/*/x64/fxc.exe" |
    Sort-Object FullName -Descending | Select-Object -First 1
if (!$fxc) { throw 'Windows SDK with FXC required' }

$files = Get-ChildItem "$PSScriptRoot/../Assets" -Recurse -Filter *.compute
$total = 0
foreach ($file in $files) {
    $kernels = Select-String -Path $file.FullName -Pattern '^\s*#pragma\s+kernel\s+(\w+)'
    if (!$kernels) { throw "No entry points in $file" }
    foreach ($match in $kernels) {
        $entry = $match.Matches[0].Groups[1].Value
        $target = [System.IO.Path]::GetTempFileName()
        try {
            & $fxc.FullName /nologo /T cs_5_0 /E $entry /Fo $target $file.FullName
            if ($LASTEXITCODE -ne 0) { throw "Compilation failed for $entry" }
            Write-Host "$($file.Name) / $entry"
            $total++
        } finally {
            Remove-Item -LiteralPath $target
        }
    }
}
if ($total -lt 12) { throw "Expected at least 12 compute entry points, found $total" }

