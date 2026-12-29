# Windows PowerShell 5.1 and PowerShell 7. No install, elevation or account required in the guest.
[CmdletBinding()]
param(
    [ValidateSet('Prepare','Sandbox','Guest','Local')][string]$Mode='Prepare',
    [string]$AppDirectory,
    [string]$FixtureDirectory,
    [string]$ReportDirectory,
    [switch]$RequireConversion,
    [switch]$FullSuite,
    [ValidateRange(20,3600)][int]$TimeoutSeconds=240
)
$ErrorActionPreference='Stop'
Set-StrictMode -Version 3
$root=Split-Path -Parent $PSScriptRoot
$id=[Guid]::NewGuid().ToString('N')
$binaries=@('HIF Assist for Canon.exe','PQ.Native.dll','LICENSE')
# Only these two synthetic 2048 x 1280 PQ charts can be staged. Never search for user photos.
$charts=[ordered]@{
    '01_PQ.HIF'='21DCAD39F0D607B9F24027A1AFAB5955245272F0084E7849EF6329BD3ACE2224'
    '03_verify.HIF'='70D06C6A70FE1C6931FC94D686D7DF1FC1A86D1E649CB795BE92FD5CC23FEB1B'
}

function Copy-TestInputs([string]$From,[string]$ChartsFrom,[string]$To) {
    [void][IO.Directory]::CreateDirectory($To)
    foreach($name in $binaries) {
        Copy-Item -LiteralPath (Join-Path $From $name) -Destination $To
    }
    foreach($name in $charts.Keys) {
        $file=Join-Path $ChartsFrom $name
        if (!(Test-Path -LiteralPath $file -PathType Leaf)) {
            if ($RequireConversion) { throw "Missing synthetic chart: $name" }
            continue
        }
        if ((Get-FileHash -LiteralPath $file).Hash -ne $charts[$name]) {throw "Unexpected synthetic chart: $name"}
        Copy-Item -LiteralPath $file -Destination $To
    }
}

function Invoke-AppCheck([string]$Flag,[string]$Result,[string[]]$Sources) {
    $arguments=@($Flag,$Result)+$Sources
    $quoted=($arguments | ForEach-Object { '"' + $_ + '"' }) -join ' '
    $app=if ($Flag -eq '--integration') {Join-Path $work 'Integration.exe'} else {Join-Path $work $binaries[0]}
    $proc=Start-Process -FilePath $app -ArgumentList $quoted -WorkingDirectory $work -PassThru -WindowStyle Hidden
    try {
        if (!$proc.WaitForExit($TimeoutSeconds*1000)) {
            $proc.Kill()
            throw "Application test timed out: $Flag"
        }
        if ($proc.ExitCode -ne 0) { throw "Application test $Flag exited with $($proc.ExitCode)" }
    } finally { $proc.Dispose() }
    $data=Get-Content -LiteralPath $Result -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($data.passed -isnot [bool] -or !$data.passed -or $data.converted -isnot [bool] -or
        $data.decoder -isnot [int] -and $data.decoder -isnot [long] -or
        $data.encoder -isnot [int] -and $data.encoder -isnot [long] -or @($data.checks).Count -lt 1) {
        throw "Missing or invalid test evidence: $Flag"
    }
    return $data
}

if ($Mode -ne 'Guest') {
    if (!$AppDirectory) { $AppDirectory=Join-Path $root 'dist\HIF Assist for Canon' }
    if (!$FixtureDirectory) { $FixtureDirectory=Join-Path $root 'tests\charts' }
    $run=Join-Path $root "tmp\vm\$id"
    $bundle=Join-Path $run 'input'
    $ReportDirectory=Join-Path $run 'reports'
    [void][IO.Directory]::CreateDirectory($ReportDirectory)
    Copy-TestInputs $AppDirectory $FixtureDirectory $bundle
    Copy-Item -LiteralPath $PSCommandPath -Destination $bundle
    if ($FullSuite) {
        Copy-Item -LiteralPath (Join-Path $root 'tmp\native\Integration.exe') -Destination $bundle
        $null=& node (Join-Path $root 'tests\reader_test.cjs') --fixtures (Join-Path $bundle 'fixtures')
        if ($LASTEXITCODE -ne 0) { throw 'Could not prepare integration fixtures.' }
    }
    if ($Mode -ne 'Local') {
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        $zip=Join-Path $run 'HIF-Assist-for-Canon-guest.zip'
        [IO.Compression.ZipFile]::CreateFromDirectory($bundle,$zip)
        $wsb=Join-Path $run 'HIF-Assist-for-Canon.wsb'
        $readOnly=[Security.SecurityElement]::Escape($bundle)
        $writeOnly=[Security.SecurityElement]::Escape($ReportDirectory)
        $extra=if ($RequireConversion) {' -RequireConversion'} else {''}
        $config=@"
<Configuration>
  <MemoryInMB>8192</MemoryInMB>
  <Networking>Disable</Networking>
  <ClipboardRedirection>Disable</ClipboardRedirection>
  <MappedFolders>
    <MappedFolder>
      <HostFolder>$readOnly</HostFolder><SandboxFolder>C:\HIFAssistInput</SandboxFolder><ReadOnly>true</ReadOnly>
    </MappedFolder>
    <MappedFolder>
      <HostFolder>$writeOnly</HostFolder><SandboxFolder>C:\HIFAssistResults</SandboxFolder><ReadOnly>false</ReadOnly>
    </MappedFolder>
  </MappedFolders>
  <LogonCommand>
    <Command>powershell.exe -NoProfile -NonInteractive -ExecutionPolicy RemoteSigned -File C:\HIFAssistInput\guest.ps1 -Mode Guest -ReportDirectory C:\HIFAssistResults -TimeoutSeconds $TimeoutSeconds$extra</Command>
  </LogonCommand>
</Configuration>
"@
        [IO.File]::WriteAllText($wsb,$config)
        Write-Output $zip,$wsb
        if ($Mode -eq 'Prepare') { return }
        $sandbox=Get-Command WindowsSandbox.exe -CommandType Application -ErrorAction SilentlyContinue
        if (!$sandbox) { throw 'Windows Sandbox is unavailable. Use the guest ZIP in a clean Windows VM.' }
        $null=Start-Process -FilePath $sandbox.Source -ArgumentList ('"'+$wsb+'"') -WindowStyle Hidden
        $summary=Join-Path $ReportDirectory 'summary.json'
        $deadline=[DateTime]::UtcNow.AddSeconds(120+3*$TimeoutSeconds)
        while (!(Test-Path -LiteralPath $summary)) {
            if ([DateTime]::UtcNow -gt $deadline) {throw 'No Windows Sandbox report arrived before the timeout.'}
            Start-Sleep -Seconds 2
        }
        $result=Get-Content -LiteralPath $summary -Raw -Encoding UTF8 | ConvertFrom-Json
        Write-Output $summary
        if (!$result.passed -or !$result.virtualGuest) {throw 'Windows Sandbox test failed or VM hardware was not identified.'}
        return
    }
    $work=$bundle
} else {
    if (!$ReportDirectory) { $ReportDirectory=Join-Path $env:TEMP "HIFAssistResults-$id" }
    [void][IO.Directory]::CreateDirectory($ReportDirectory)
    $work=Join-Path $env:TEMP "HIFAssistForCanon-$id"
    Copy-TestInputs $PSScriptRoot $PSScriptRoot $work
    if (Test-Path -LiteralPath "$PSScriptRoot\Integration.exe" -PathType Leaf) {
        $FullSuite=$true
        Copy-Item -LiteralPath "$PSScriptRoot\Integration.exe" -Destination $work
        Copy-Item -LiteralPath "$PSScriptRoot\fixtures" -Destination $work -Recurse
    }
}

$summary=Join-Path $ReportDirectory 'summary.json'
if (Test-Path -LiteralPath $summary) {throw "Use a fresh results directory: $ReportDirectory"}
Write-Output $summary
$report=[ordered]@{passed=$false;mode=$Mode;virtualGuest=$false;converted=$false;started=[DateTime]::UtcNow.ToString('o')}
try {
    $machine=Get-CimInstance Win32_ComputerSystem
    $os=Get-CimInstance Win32_OperatingSystem
    $report.machine="$($machine.Manufacturer) $($machine.Model)"
    $report.virtualGuest=($Mode -eq 'Guest' -and $report.machine -match 'Virtual Machine|VirtualBox|VMware|QEMU|KVM|Parallels|Xen|HVM domU')
    $report.hypervisorPresent=[bool]$machine.HypervisorPresent
    $report.windows="$($os.Caption) $($os.Version) $($os.OSArchitecture)"
    $report.framework=(Get-ItemProperty -LiteralPath 'HKLM:\SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full').Release
    $report.inputs=@(Get-ChildItem -LiteralPath $work -File | ForEach-Object {
        [ordered]@{name=$_.Name;sha256=(Get-FileHash -LiteralPath $_.FullName).Hash}
    })
    $photos=@(Get-ChildItem -LiteralPath $work -File -Filter '*.HIF' | Sort-Object Name | Select-Object -ExpandProperty FullName)
    $report.simulatedMissing=Invoke-AppCheck '--test-no-codec' (Join-Path $ReportDirectory 'missing.json') @()
    $missing=$report.simulatedMissing
    if ($missing.decoder -ne 0 -or $missing.encoder -ne 0 -or $missing.converted) {throw 'Simulated missing codec did not fail closed.'}
    $report.actual=Invoke-AppCheck '--self-test' (Join-Path $ReportDirectory 'system.json') $photos
    $native=$report.actual
    $report.converted=$native.converted
    $report.expectedConversion=[bool](($native.decoder -band 1) -and $native.encoder -and $photos.Count)
    if ($report.expectedConversion -ne $native.converted) {throw 'Conversion result disagrees with the detected codec capabilities.'}
    if ($RequireConversion -and !$native.converted) {throw 'A real export was required but did not run.'}
    $report.fullSuite=$false
    if ($FullSuite -and $native.converted) {
        if ($photos.Count -ne 2) {throw 'The full suite requires both charts.'}
        $report.integration=Invoke-AppCheck '--integration' (Join-Path $ReportDirectory 'integration.json') ($photos+@("$work\fixtures"))
        if (!$report.integration.converted -or $report.integration.checks.Count -lt 80) {throw 'Integration coverage incomplete.'}
        $report.fullSuite=$true
    }
    if ($Mode -eq 'Guest' -and !$report.virtualGuest) {throw 'No recognizable guest hardware. This is not evidence of a VM test.'}
    $report.passed=$true
} catch {
    $report.error=$_.Exception.Message
    throw
} finally {
    $report.finished=[DateTime]::UtcNow.ToString('o')
    $report|ConvertTo-Json -Depth 12|Set-Content -LiteralPath "$summary.part" -Encoding UTF8
    [IO.File]::Move("$summary.part",$summary)
}
Write-Output "Mode=$Mode VM=$($report.virtualGuest) passed=$($report.passed) converted=$($report.converted)"
