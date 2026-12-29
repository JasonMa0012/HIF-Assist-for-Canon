param([switch]$SkipNative, [switch]$Test)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$work=Join-Path $root 'tmp\native'
$out=Join-Path $root 'dist\HIF Assist for Canon'
$source=Join-Path $root 'native'
New-Item -Path $work,$out -ItemType Directory -Force | Out-Null
& node "$PSScriptRoot\resources.cjs" "$work\curves.gz"
if ($LASTEXITCODE) {throw "Resource generation failed"}
$dv=Get-ChildItem 'C:\Program Files\dotnet\sdk' -Directory | Where-Object {Test-Path "$($_.FullName)\Roslyn\bincore\csc.dll"} | Sort-Object {[version]($_.Name.Split('-')[0])} -Descending | Select-Object -First 1
$csc=Join-Path $dv.FullName 'Roslyn\bincore\csc.dll'
$framework="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$refs='mscorlib','System','System.Core','System.Drawing','System.Windows.Forms','System.Web.Extensions' | ForEach-Object { "/r:$framework\$_.dll" }
if (!$SkipNative) {
    $lookup='C:\Program Files (x86)\Microsoft Visual Studio\Installer\vswhere.exe'
    $vs=& $lookup -all -prerelease -products '*' -property installationPath | Where-Object { Test-Path "$_\VC\Auxiliary\Build\vcvars64.bat" } | Select-Object -First 1
    $vc=(Get-ChildItem -Directory "$vs\VC\Tools\MSVC" | Where-Object {Test-Path "$($_.FullName)\bin\Hostx64\x64\cl.exe"} | Sort-Object Name -Descending | Select-Object -First 1).FullName
    $sdk='C:\Program Files (x86)\Windows Kits\10'
    $ver=(Get-ChildItem -Directory "$sdk\Include" | Where-Object {Test-Path "$($_.FullName)\um\d3d11.h"} | Sort-Object {[version]$_.Name} -Descending | Select-Object -First 1).Name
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
    & dotnet $csc @flags @refs /target:exe "/out:$work\check.exe" "$source\Engine.cs" "$root\tests\EngineCheck.cs"
    if ($LASTEXITCODE) {throw 'Test build failed'}
    & dotnet $csc @flags @refs /target:exe "/out:$work\PickerCheck.exe" "$source\Views.cs" "$source\Glyphs.cs" "$source\Picker.cs" "$root\tests\PickerCheck.cs"
    if ($LASTEXITCODE) {throw 'Dropdown test build failed'}
    Copy-Item "$out\PQ.Native.dll" $work -Force
}
$files=Get-ChildItem $source -Filter '*.cs' -File | Sort-Object Name | Select-Object -ExpandProperty FullName
$flags+="/resource:$work\curves.gz,PQ.Model"
$flags+="/win32icon:$root\store\HIFAssistForCanon.ico"
$flags+="/win32manifest:$source\PQ.manifest"
$flags+="/pathmap:$root=."
$flags+="/codepage:65001"
& dotnet $csc @flags @refs /target:winexe "/out:$out\HIF Assist for Canon.exe" @files
if ($LASTEXITCODE) {throw 'Windows UI build failed'}
if ($Test) {
    & dotnet $csc @flags @refs /define:TEST /target:exe "/out:$work\Integration.exe" @files "$root\tests\NativeTests.cs" "$root\tests\CapabilityTests.cs" "$root\tests\SnapshotTests.cs"
    if ($LASTEXITCODE) {throw 'Integration test build failed'}
}
Copy-Item -LiteralPath "$root\LICENSE" -Destination $out -Force
Compress-Archive -LiteralPath "$out\HIF Assist for Canon.exe","$out\PQ.Native.dll","$out\LICENSE" -DestinationPath "$root\dist\HIF-Assist-for-Canon.zip" -Force
Get-ChildItem -LiteralPath "$out\HIF Assist for Canon.exe","$out\PQ.Native.dll","$root\dist\HIF-Assist-for-Canon.zip" | Select-Object Name,Length
