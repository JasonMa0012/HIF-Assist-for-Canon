# Run build/windows.ps1 before this script. No installation, signing, or upload.
[CmdletBinding()]
param(
    [string]$IdentityName,
    [string]$Publisher,
    [string]$PublisherDisplayName,
    [string]$DisplayName,
    [string]$Version='1.0.0.0',
    [string]$OutputDirectory
)
$ErrorActionPreference='Stop'
$root=Split-Path -Parent $PSScriptRoot
$release=Join-Path $root 'dist\HIF Assist for Canon'
$binaries=@('HIF Assist for Canon.exe','PQ.Native.dll')
$inputs=$binaries+@('LICENSE')
$store=Join-Path $root 'store'
$manifest='AppxManifest.xml'
$xml=[xml][IO.File]::ReadAllText((Join-Path $store $manifest))
$identity=$xml.Package.Identity
$props=$xml.Package.Properties
$visual=$xml.Package.Applications.Application.VisualElements
$given=@($IdentityName,$Publisher,$PublisherDisplayName,$DisplayName |
    Where-Object { ![string]::IsNullOrWhiteSpace($_) })
if ($given.Count -ne 0 -and $given.Count -ne 4) {
    throw 'Supply IdentityName, Publisher, PublisherDisplayName and DisplayName together, or omit all four for preview.'
}
$preview=$given.Count -eq 0
if (!$preview) {
    if ($IdentityName -cnotmatch '^[a-zA-Z0-9.-]{3,50}$' -or $Publisher -cnotmatch '^CN=.+' -or
        $IdentityName -eq $identity.Name -or $Publisher -eq $identity.Publisher) {
        throw 'Use the exact name and publisher from the app identity page in Partner Center.'
    }
    $identity.Name=$IdentityName
    $identity.Publisher=$Publisher
    $props.PublisherDisplayName=$PublisherDisplayName
    $props.DisplayName=$DisplayName
    $visual.DisplayName=$DisplayName
}
if ($Version -notmatch '^[1-9]\d{0,4}\.\d{1,5}\.\d{1,5}\.0$' -or
    ($Version.Split('.') | Where-Object { [int]$_ -gt 65535 }) -or ([version]$Version).ToString() -ne $Version) {
    throw 'Use Major.Minor.Build.0, with Major >= 1 and each field <= 65535.'
}
$identity.Version=$Version
$filename=if ($preview) { "HIF-Assist-for-Canon-$Version-x64-preview.msix" } else { "HIF-Assist-for-Canon-$Version-x64.msix" }
if (!$OutputDirectory) { $OutputDirectory=Join-Path $root 'dist' }
$kits=Join-Path ([Environment]::GetFolderPath('ProgramFilesX86')) 'Windows Kits\10\bin'
$tool=Get-ChildItem -Path "$kits\*\x64\makeappx.exe" -File |
    Where-Object { $_.Directory.Parent.Name -match '^10\.0\.\d+\.\d+$' } |
    Sort-Object { [version]$_.Directory.Parent.Name } -Descending | Select-Object -First 1
if (!$tool) { throw 'Install the Windows 10 or 11 SDK with MakeAppx.exe.' }
foreach ($file in $inputs) {
    $path=Join-Path $release $file
    if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Build first. Missing $path" }
    if ($file -notin $binaries) {continue}
    $bytes=[IO.File]::ReadAllBytes($path)
    $pe=[BitConverter]::ToInt32($bytes,60)
    if ([BitConverter]::ToUInt32($bytes,$pe) -ne 0x4550 -or [BitConverter]::ToUInt16($bytes,$pe+4) -ne 0x8664) {
        throw "Expected an x64 executable for $file"
    }
    if ($file -eq 'HIF Assist for Canon.exe' -and [Text.Encoding]::ASCII.GetString($bytes).Contains('Microsoft.Web.WebView2.')) {
        throw 'The previous WebView2 build cannot be packaged here. Rebuild the native Windows app first.'
    }
}
$work=(New-Item -Path (Join-Path $root 'tmp\store') -ItemType Directory -Force).FullName
$id=[guid]::NewGuid().ToString('N')
$run=(New-Item -Path (Join-Path $work $id) -ItemType Directory).FullName
try {
    $stage=(New-Item -Path (Join-Path $run 'payload') -ItemType Directory).FullName
    $verified=Join-Path $run 'unpacked'
    foreach ($file in $inputs) {
        Copy-Item -LiteralPath (Join-Path $release $file) -Destination $stage
    }
    & (Join-Path $store 'icons.ps1') -Assets (Join-Path $stage 'Assets')
    $xml.Save((Join-Path $stage $manifest))
    $package=Join-Path $run $filename
    & $tool.FullName pack /d $stage /p $package /o
    if ($LASTEXITCODE -ne 0) { throw "MakeAppx pack failed ($LASTEXITCODE)." }
    & $tool.FullName unpack /p $package /d $verified /o
    if ($LASTEXITCODE -ne 0) { throw "MakeAppx unpack failed ($LASTEXITCODE)." }
    $expected=$inputs+@($manifest,'Assets\Logo44.png','Assets\Logo50.png','Assets\Logo150.png')
    foreach ($file in $expected) {
        if ((Get-FileHash -LiteralPath (Join-Path $stage $file)).Hash -ne
            (Get-FileHash -LiteralPath (Join-Path $verified $file)).Hash) {
            throw "File changed during packaging: $file"
        }
    }
    foreach ($item in Get-ChildItem -LiteralPath $verified -File -Recurse) {
        $name=$item.FullName.Substring($verified.Length+1)
        if ($expected -notcontains $name -and $name -notin @('AppxBlockMap.xml','[Content_Types].xml')) {
            throw "Unexpected package file: $name"
        }
    }
    $dest=(New-Item -Path $OutputDirectory -ItemType Directory -Force).FullName
    $final=Join-Path $dest $filename
    Copy-Item -LiteralPath $package -Destination $final -Force
    if ($preview) { Write-Warning 'Local preview identity only. Do not submit this package.' }
    Write-Host "Verified unsigned package  $final"
} finally {
    # Only remove the temporary staging folder created by this invocation.
    $target=(Resolve-Path -LiteralPath $run).ProviderPath
    if ((Split-Path -Parent $target) -eq $work -and (Split-Path -Leaf $target) -eq $id) {
        Remove-Item -LiteralPath $target -Recurse -Force
    }
}
