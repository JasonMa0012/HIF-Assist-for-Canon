# Read-only check before/after reboot. No elevation required.
$ErrorActionPreference='Stop'
$os=Get-CimInstance Win32_OperatingSystem
$pc=Get-CimInstance Win32_ComputerSystem
$cpu=Get-CimInstance Win32_Processor | Select-Object -First 1
$features=Get-CimInstance Win32_OptionalFeature
$info=[ordered]@{
    Windows=$os.Caption
    Model=$pc.Model
    LastBoot=$os.LastBootUpTime
    HypervisorPresent=$pc.HypervisorPresent
    # Some hosts mask CPU flags once the Windows hypervisor owns them.
    FirmwareVirtualization=if ($pc.HypervisorPresent) {'Check WHP below'} else {$cpu.VirtualizationFirmwareEnabled}
}
foreach ($name in @('VirtualMachinePlatform','HypervisorPlatform','Microsoft-Hyper-V-All','Containers-DisposableClientVM')) {
    $feature=$features | Where-Object Name -eq $name
    $info[$name]=if (!$feature) {'Not present'} elseif ($feature.InstallState -eq 1) {'Enabled'} else {'Not enabled'}
}
if (!('PQChecks.WindowsHypervisor' -as [type])) {
    Add-Type -Namespace PQChecks -Name WindowsHypervisor -MemberDefinition @'
[System.Runtime.InteropServices.DllImport("WinHvPlatform.dll", ExactSpelling=true)]
public static extern int WHvGetCapability(uint code, out int present, uint bufferBytes, out uint written);
'@
}
$present=0
$written=[uint32]0
try {
    $result=[PQChecks.WindowsHypervisor]::WHvGetCapability(0,[ref]$present,4,[ref]$written)
    $info.WHPRunning=$result -eq 0 -and $written -eq 4 -and $present -ne 0
    if ($result -ne 0) { $info.WHPResult='0x{0:X8}' -f $result }
} catch {
    $info.WHPRunning=$false
    $info.WHPResult=$_.Exception.GetBaseException().Message
}
[pscustomobject]$info
