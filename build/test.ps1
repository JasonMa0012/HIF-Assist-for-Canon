# Requires the desktop build tools, Python + NumPy / pillow-heif / PyAV, and ExifTool.
[CmdletBinding()]
param(
    [string[]]$Photos=@(),
    [string]$Python,
    [string]$ExifTool,
    [switch]$SkipBuild
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version 3
$root=Split-Path -Parent $PSScriptRoot
$additional=@($Photos | ForEach-Object { (Resolve-Path -LiteralPath $_).Path })
$test=Join-Path $root ('tmp\tests\'+[Guid]::NewGuid().ToString('N'))
[void][IO.Directory]::CreateDirectory($test)
Write-Output "Test artifacts: $test"
function Invoke-Checked([string]$Program,[string[]]$Parameters) {
    & $Program @Parameters
    if ($LASTEXITCODE -ne 0) { throw "$Program exited with $LASTEXITCODE" }
}
function Read-Report([string]$File) {
    $data=Get-Content -Raw -Encoding UTF8 -LiteralPath $File | ConvertFrom-Json
    if (!$data.passed -or !$data.converted) {throw "Export checks failed: $($data.error)"}
    Write-Host "$($data.checks.Count) checks passed, $($data.encodes) encodes, $($data.provider), $($data.chroma)"
    return $data
}
Push-Location $root
try {
    if (!$Python) {
        $Python=if(Test-Path '.venv\Scripts\python.exe'){'.venv\Scripts\python.exe'}else{'python.exe'}
    }
    if (!$ExifTool) {
        $localTool='.tools\node_modules\exiftool-vendored.exe\bin\exiftool.exe'
        $ExifTool=if(Test-Path $localTool){$localTool}else{(Get-Command exiftool.exe).Source}
    }
    if (!$SkipBuild) { & "$PSScriptRoot\windows.ps1" -Test }
    Invoke-Checked '.\tmp\native\PickerCheck.exe' @()
    $partial=New-Item -Path "$test\partial" -ItemType Directory
    Copy-Item -LiteralPath '.\dist\HIF Assist for Canon\HIF Assist for Canon.exe' -Destination $partial.FullName
    $partialReport="$test\missing-native.json"
    $process=Start-Process -FilePath "$partial\HIF Assist for Canon.exe" -WorkingDirectory $partial.FullName -WindowStyle Hidden -PassThru -ArgumentList "--self-test `"$partialReport`""
    try {
        if (!$process.WaitForExit(30000)) { $process.Kill(); throw 'Missing native library test timed out' }
        $result=Get-Content -LiteralPath $partialReport -Raw -Encoding UTF8 | ConvertFrom-Json
        if ($process.ExitCode -ne 0 -or !$result.passed -or !$result.missingNative -or $result.converted) {
            throw 'Incomplete portable install was not handled safely'
        }
    } finally { $process.Dispose() }
    Invoke-Checked 'node' @('tests/canon_test.cjs')
    Invoke-Checked 'node' @('tests/curve_docs.cjs')
    Invoke-Checked 'node' @('tests/options_test.cjs')
    Invoke-Checked 'node' @('tests/reader_test.cjs','--fixtures',"$test\fixtures")
    Invoke-Checked $Python @('-B','tests/engine_verify.py')
    $charts=@('tests\charts\01_PQ.HIF','tests\charts\03_verify.HIF')
    $tagged="$test\tagged.HIF"
    $previousLocale=$env:LC_ALL
    try {
        $env:LC_ALL='C'
        Invoke-Checked $ExifTool @('-o',$tagged,'-Exif:Make=Test','-Exif:Model=Demo','-Exif:ImageDescription=Local test',
            '-GPSLatitude=12.3','-GPSLatitudeRef=N','-GPSLongitude=23.4','-GPSLongitudeRef=E',
            '-XMP:Title=Test','-XMP:Rating=3','-XMP:Subject=Color',$charts[0])
    } finally { $env:LC_ALL=$previousLocale }
    $sources=@($tagged)+$additional
    if ($sources.Count -eq 1) { $sources+=$charts[1] }
    $report="$test\integration.json"
    & '.\tmp\native\Integration.exe' --integration $report @charts "$test\fixtures" @sources
    $code=$LASTEXITCODE
    $app=Read-Report $report
    if ($code -ne 0) {throw "Integration tests exited with $code"}
    $verify=@('-B','tests/metadata.py','--exiftool',$ExifTool)
    Invoke-Checked $Python ($verify+@($charts[0],$app.outputs[0],'--native','dist\HIF Assist for Canon\PQ.Native.dll'))
    Invoke-Checked $Python ($verify+@($charts[1],$app.outputs[1]))
    $formats=Join-Path $app.folder 'formats'
    if ($app.encoder8) {
        Invoke-Checked $Python ($verify+@($charts[0],"$formats\heif8.heif",'--bits','8'))
    }
    foreach ($sample in 'jpg8.jpg','png8.png','png16.png') {
        $depth=if ($sample -eq 'png16.png') {'16'} else {'8'}
        Invoke-Checked $Python @('-B','tests/raster.py',$charts[0],"$formats\$sample",$depth,'--exiftool',$ExifTool)
    }
    for($i=0;$i -lt $sources.Count;++$i) {
        $stem=Join-Path $app.folder ('raster\{0:D3}' -f ($i+1))
        Invoke-Checked $Python @('-B','tests/raster.py',$sources[$i],"$stem.jpg",'8','--exiftool',$ExifTool)
        Invoke-Checked $Python @('-B','tests/raster.py',$sources[$i],"$stem.png",'16','--exiftool',$ExifTool)
    }
    $report="$test\metadata.json"
    $cmd=(@('--self-test',$report)+$sources | ForEach-Object {'"'+$_+'"'}) -join ' '
    $proc=Start-Process -FilePath '.\dist\HIF Assist for Canon\HIF Assist for Canon.exe' -ArgumentList $cmd -WorkingDirectory $root -WindowStyle Hidden -PassThru
    try {
        if (!$proc.WaitForExit(120000*($sources.Count+1))) { $proc.Kill(); throw 'Export timed out' }
        $app=Read-Report $report
        if ($proc.ExitCode -ne 0) {throw "Export tests exited with $($proc.ExitCode)"}
    } finally { $proc.Dispose() }
    for($i=0;$i -lt $sources.Count;++$i) {
        Invoke-Checked $Python ($verify+@($sources[$i],$app.outputs[$i]))
    }
    & "$PSScriptRoot\guest.ps1" -Mode Local -RequireConversion -FullSuite
    & "$PSScriptRoot\store.ps1"
    $vm=@(& "$PSScriptRoot\guest.ps1" -Mode Prepare -RequireConversion -FullSuite)
    Copy-Item -LiteralPath $vm[0] -Destination 'dist\HIF-Assist-for-Canon-guest.zip' -Force
    Write-Output "Local suite passed. Guest package prepared, run separately in a VM: $($vm[0])"
} finally {
    Pop-Location
}
