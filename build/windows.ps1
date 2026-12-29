param([switch]$SkipNative, [switch]$Test, [switch]$Initialize)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$work=Join-Path $root 'tmp\native'
$out=Join-Path $root 'dist\HIF Assist for Canon'
$source=Join-Path $root 'native'

# Only _Init.bat opts into installing tools. Use the same probes before and after
# installation, including standard install locations not yet on this process's PATH.
function Resolve-BuildTool($name, $package, [scriptblock]$find, [string[]]$options=@()) {
    $tool=& $find
    if ($tool) { return $tool }
    if (!$Initialize) { throw "Missing $name. Run _Init.bat to install the build tools." }
    if (!(Get-Command winget.exe -ErrorAction SilentlyContinue)) {
        throw "Missing $name. Install Microsoft App Installer (winget) or install $name manually."
    }
    Write-Host "Installing $name..."
    & winget.exe install --id $package --exact --source winget --accept-package-agreements --accept-source-agreements --disable-interactivity @options | Out-Host
    if ($LASTEXITCODE -ne 0) { throw "WinGet failed to install $package (exit $LASTEXITCODE)." }
    $tool=& $find
    if (!$tool) { throw "Could not locate $name after installing $package. Check the installation and rerun _Init.bat." }
    return $tool
}

$node=Resolve-BuildTool 'Node.js' 'OpenJS.NodeJS.LTS' {
    $cmd=Get-Command node.exe -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    $path="$env:ProgramW6432\nodejs\node.exe"
    if (Test-Path -LiteralPath $path) { return $path }
}
$compiler=Resolve-BuildTool '.NET SDK' 'Microsoft.DotNet.SDK.10' {
    $hosts=@("$env:ProgramW6432\dotnet\dotnet.exe")
    $cmd=Get-Command dotnet.exe -ErrorAction SilentlyContinue
    if ($cmd) { $hosts+=$cmd.Source }
    foreach ($exe in $hosts) {
        if (!(Test-Path -LiteralPath $exe)) { continue }
        $dir=Join-Path (Split-Path -Parent $exe) 'sdk'
        $sdk=Get-ChildItem -LiteralPath $dir -Directory -ErrorAction SilentlyContinue |
            Where-Object { Test-Path -LiteralPath "$($_.FullName)\Roslyn\bincore\csc.dll" } |
            Sort-Object {[version]($_.Name.Split('-')[0])} -Descending | Select-Object -First 1
        if ($sdk) { return @{ dotnet=$exe; csc="$($sdk.FullName)\Roslyn\bincore\csc.dll" } }
    }
}
$dotnet=$compiler.dotnet
$csc=$compiler.csc
if (!$SkipNative) {
    $toolsRoot=[Environment]::GetFolderPath('ProgramFilesX86')
    $vc=Resolve-BuildTool 'Visual Studio C++ x64 tools' 'Microsoft.VisualStudio.2022.BuildTools' {
        $lookup="$toolsRoot\Microsoft Visual Studio\Installer\vswhere.exe"
        if (!(Test-Path -LiteralPath $lookup)) { return }
        foreach ($vs in (& $lookup -all -prerelease -products '*' -property installationPath)) {
            $tools=Get-ChildItem -LiteralPath "$vs\VC\Tools\MSVC" -Directory -ErrorAction SilentlyContinue |
                Where-Object {
                    (Test-Path -LiteralPath "$($_.FullName)\bin\Hostx64\x64\cl.exe") -and
                    (Test-Path -LiteralPath "$($_.FullName)\bin\Hostx64\x64\link.exe") -and
                    (Test-Path -LiteralPath "$($_.FullName)\lib\x64\libcmt.lib")
                } | Sort-Object Name -Descending | Select-Object -First 1
            if ($tools) { return $tools.FullName }
        }
    } @('--override','--wait --passive --add Microsoft.VisualStudio.Workload.VCTools --includeRecommended')
    $sdk="$toolsRoot\Windows Kits\10"
    $ver=Resolve-BuildTool 'Windows SDK' 'Microsoft.WindowsSDK.10.0.26100' {
        Get-ChildItem -LiteralPath "$sdk\Include" -Directory -ErrorAction SilentlyContinue |
            Where-Object {
                (Test-Path -LiteralPath "$($_.FullName)\um\d3d11.h") -and
                (Test-Path -LiteralPath "$($_.FullName)\cppwinrt\winrt\Windows.Management.Deployment.h") -and
                (Test-Path -LiteralPath "$sdk\Lib\$($_.Name)\um\x64\windowsapp.lib") -and
                (Test-Path -LiteralPath "$sdk\Lib\$($_.Name)\ucrt\x64\ucrt.lib")
            } | Sort-Object {[version]$_.Name} -Descending | Select-Object -First 1 -ExpandProperty Name
    }
}

New-Item -Path $work,$out -ItemType Directory -Force | Out-Null
& $node "$PSScriptRoot\resources.cjs" "$work\curves.gz"
if ($LASTEXITCODE) {throw "Resource generation failed"}
$framework="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs='mscorlib','System','System.Core','System.Drawing','System.Windows.Forms','System.Web.Extensions' | ForEach-Object { "/r:$framework\$_.dll" }
if (!$SkipNative) {
    $inc="$sdk\Include\$ver"
    $lib="$sdk\Lib\$ver"
    Push-Location $work
    try {
        & "$vc\bin\Hostx64\x64\cl.exe" /nologo /std:c++17 /O2 /fp:precise /EHsc /W3 /utf-8 /MT /LD /MP /I "$vc\include" /I "$inc\ucrt" /I "$inc\shared" /I "$inc\um" /I "$inc\winrt" /I "$inc\cppwinrt" windowsapp.lib "$source\decode.cpp" "$source\encode.cpp" "$source\pixels.cpp" mfplat.lib mf.lib mfuuid.lib ole32.lib oleaut32.lib windowscodecs.lib d2d1.lib d3d11.lib dxguid.lib shell32.lib shlwapi.lib gdi32.lib user32.lib /link "/LIBPATH:$vc\lib\x64" "/LIBPATH:$lib\ucrt\x64" "/LIBPATH:$lib\um\x64" /IMPLIB:PQ.Native.lib "/OUT:$out\PQ.Native.dll"
        if ($LASTEXITCODE) {throw 'Native build failed'}
    } finally { Pop-Location }
}
$flags=@('/nologo','/optimize+','/nostdlib+','/platform:x64','/deterministic','/nowarn:0649')
if ($Test) {
    & $dotnet $csc @flags @refs /target:exe "/out:$work\check.exe" "$source\Engine.cs" "$root\tests\EngineCheck.cs"
    if ($LASTEXITCODE) {throw 'Test build failed'}
    & $dotnet $csc @flags @refs /target:exe "/out:$work\PickerCheck.exe" "$source\Views.cs" "$source\Glyphs.cs" "$source\Picker.cs" "$root\tests\PickerCheck.cs"
    if ($LASTEXITCODE) {throw 'Dropdown test build failed'}
    Copy-Item "$out\PQ.Native.dll" $work -Force
}
$files=Get-ChildItem $source -Filter '*.cs' -File | Sort-Object Name | Select-Object -ExpandProperty FullName
$flags+="/resource:$work\curves.gz,PQ.Model"
$flags+="/win32icon:$root\store\HIFAssistForCanon.ico"
$flags+="/win32manifest:$source\PQ.manifest"
$flags+="/pathmap:$root=."
$flags+="/codepage:65001"
& $dotnet $csc @flags @refs /target:winexe "/out:$out\HIF Assist for Canon.exe" @files
if ($LASTEXITCODE) {throw 'Windows UI build failed'}
if ($Test) {
    & $dotnet $csc @flags @refs /define:TEST /target:exe "/out:$work\Integration.exe" @files "$root\tests\NativeTests.cs" "$root\tests\CapabilityTests.cs" "$root\tests\SnapshotTests.cs"
    if ($LASTEXITCODE) {throw 'Integration test build failed'}
}
Copy-Item -LiteralPath "$root\LICENSE" -Destination $out -Force
Compress-Archive -LiteralPath "$out\HIF Assist for Canon.exe","$out\PQ.Native.dll","$out\LICENSE" -DestinationPath "$root\dist\HIF-Assist-for-Canon.zip" -Force
Get-ChildItem -LiteralPath "$out\HIF Assist for Canon.exe","$out\PQ.Native.dll","$root\dist\HIF-Assist-for-Canon.zip" | Select-Object Name,Length
