# Runs the installer's own rules without installing anything, and without a window.
param([string]$Out = "$env:TEMP\layerherder-installer-tests")
$ErrorActionPreference = 'Stop'
$iscc = "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe", "${env:ProgramFiles(x86)}\Inno Setup 6\ISCC.exe" | Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $iscc) { throw 'Inno Setup 6 is not installed' }
if (Test-Path $Out) { throw "$Out already exists" }
$env:LH_OUT = (New-Item -ItemType Directory $Out).FullName
try {
    & $iscc /Qp "$PSScriptRoot\InstallerTests.iss"
    if ($LASTEXITCODE) { throw "Inno Setup stopped with $LASTEXITCODE" }
    $run = Start-Process "$env:LH_OUT\installer-tests.exe" -ArgumentList '/VERYSILENT', '/SUPPRESSMSGBOXES', "/OUTDIR=`"$env:LH_OUT`"" -PassThru -WindowStyle Hidden
    if (-not $run.WaitForExit(30000)) { $run.Kill($true); throw 'the tests did not end' }
    $result = Join-Path $env:LH_OUT 'result.txt'
    if (-not (Test-Path $result)) { throw 'no result' }
    $lines = @(Get-Content $result)
    # The plug-in's JSON reader is strict, so each written config.json must be too.
    foreach ($file in Get-ChildItem $env:LH_OUT -Filter 'config-*.json') {
        try {
            $text = [IO.File]::ReadAllText($file.FullName)
            [System.Text.Json.JsonDocument]::Parse($text).Dispose()
            $lines += "ok   $($file.BaseName): strict JSON"
        } catch { $lines += "FAIL $($file.BaseName): not strict JSON: $text" }
    }
    $lines
    $failed = @($lines -match '^FAIL').Count
    "$(@($lines -match '^ok').Count) passed, $failed failed"
    if ($failed) { exit 1 }
} finally {
    Start-Sleep -Milliseconds 500
    Remove-Item -Recurse -Force $env:LH_OUT -ErrorAction SilentlyContinue
}
