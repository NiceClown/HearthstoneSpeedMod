# SpeedMod fork - build script
#
# Builds SpeedMod.dll (runtime), SpeedModPatcher.exe (CLI) and SpeedModLauncher.exe (GUI)
# into .\dist. Requires only the .NET Framework compiler bundled with Windows
# (no SDK, no NuGet).
#
# Usage:
#   powershell -ExecutionPolicy Bypass -File .\build.ps1
#   powershell -ExecutionPolicy Bypass -File .\build.ps1 -HearthstonePath "E:\Program Files (x86)\Hearthstone"

[CmdletBinding()]
param(
    # Folder that contains Hearthstone_Data\Managed. Used for reference assemblies.
    [string]$HearthstonePath = '',

    [string]$Configuration = 'Release'
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

$csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if (-not (Test-Path $csc)) {
    $csc = Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe'
}
if (-not (Test-Path $csc)) {
    throw 'C# compiler (csc.exe) not found. Install .NET Framework 4.x.'
}

function Find-Hearthstone {
    param([string]$Explicit)

    if ($Explicit) {
        if (Test-Path (Join-Path $Explicit 'Hearthstone_Data\Managed')) { return $Explicit }
        throw "Not a Hearthstone folder: $Explicit"
    }

    $candidates = @()
    foreach ($regPath in @(
        'HKLM:\SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall\Hearthstone',
        'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\Hearthstone'
    )) {
        try {
            $loc = (Get-ItemProperty -Path $regPath -ErrorAction SilentlyContinue).InstallLocation
            if ($loc) { $candidates += $loc }
        } catch { }
    }
    foreach ($drive in (Get-PSDrive -PSProvider FileSystem | Where-Object { $_.Free -ne $null })) {
        $candidates += (Join-Path $drive.Root 'Program Files (x86)\Hearthstone')
        $candidates += (Join-Path $drive.Root 'Program Files\Hearthstone')
        $candidates += (Join-Path $drive.Root 'Games\Hearthstone')
    }

    foreach ($candidate in $candidates) {
        if (Test-Path (Join-Path $candidate 'Hearthstone_Data\Managed\Assembly-CSharp.dll')) {
            return $candidate
        }
    }

    throw 'Hearthstone not found. Pass -HearthstonePath "X:\path\to\Hearthstone".'
}

$game = Find-Hearthstone $HearthstonePath
$managed = Join-Path $game 'Hearthstone_Data\Managed'
Write-Host "Reference assemblies: $managed"

$dist = Join-Path $root 'dist'
New-Item -ItemType Directory -Force $dist | Out-Null

$unityCore = Join-Path $managed 'UnityEngine.CoreModule.dll'
$unityInput = Join-Path $managed 'UnityEngine.InputLegacyModule.dll'
$unityJson = Join-Path $managed 'UnityEngine.JSONSerializeModule.dll'
$unityImgui = Join-Path $managed 'UnityEngine.IMGUIModule.dll'
$unityText = Join-Path $managed 'UnityEngine.TextRenderingModule.dll'
$cecil = Join-Path $root 'lib\Mono.Cecil.dll'
$core = Join-Path $root 'src\Common\InstallerCore.cs'
$loc = Join-Path $root 'src\Common\Localization.cs'
$updater = Join-Path $root 'src\Common\GitHubUpdater.cs'
$bgDataCore = Join-Path $root 'src\Common\BgDataCore.cs'
$casc = Join-Path $root 'src\Common\CascTools.cs'
$assets = Join-Path $root 'src\Common\EmbeddedAssets.cs'
$darkControls = Join-Path $root 'src\Launcher\DarkControls.cs'
$bgBrowser = Join-Path $root 'src\Launcher\BgBrowserForm.cs'
$icon = Join-Path $root 'src\Assets\app.ico'
$bgSeedRu = Join-Path $root 'src\Assets\bgdata_ru.json.gz'
$bgSeedEn = Join-Path $root 'src\Assets\bgdata_en.json.gz'

if (-not (Test-Path $icon)) {
    Write-Host 'Icon missing, generating it ...'
    & powershell -ExecutionPolicy Bypass -File (Join-Path $root 'make_icon.ps1')
    if ($LASTEXITCODE -ne 0) { throw 'Icon generation failed.' }
}

foreach ($file in @($unityCore, $unityInput, $unityJson, $unityImgui, $unityText, $cecil, $core, $loc, $updater, $bgDataCore, $casc, $assets, $darkControls, $bgBrowser, $icon, $bgSeedRu, $bgSeedEn)) {
    if (-not (Test-Path $file)) { throw "Missing build dependency: $file" }
}

# Hearthstone-style UI art (see tools/slice_assets.ps1). Every file in
# src\Assets\ui\launcher is embedded into SpeedModLauncher.exe as
# ui.launcher.<file>; every file in src\Assets\ui\capsule into SpeedMod.dll as
# ui.capsule.<file>.
function Get-UiResourceArgs {
    param([string]$Folder, [string]$Prefix)

    $dir = Join-Path $root $Folder
    $list = @()
    if (Test-Path $dir) {
        foreach ($f in (Get-ChildItem $dir -File | Sort-Object Name)) {
            $list += "/resource:$($f.FullName),$Prefix.$($f.Name)"
        }
    }
    return ,$list
}
$uiLauncherRes = Get-UiResourceArgs 'src\Assets\ui\launcher' 'ui.launcher'
$uiCapsuleRes = Get-UiResourceArgs 'src\Assets\ui\capsule' 'ui.capsule'
Write-Host "UI art resources: launcher $($uiLauncherRes.Count), capsule $($uiCapsuleRes.Count)"

function Invoke-Csc {
    param([string[]]$Arguments, [string]$What)

    & $csc $Arguments
    if ($LASTEXITCODE -ne 0) { throw "$What build failed." }
}

Write-Host 'Building SpeedMod.dll ...'
Invoke-Csc -What 'SpeedMod.dll' -Arguments (@(
    '/nologo', '/target:library', '/optimize+',
    "/out:$dist\SpeedMod.dll",
    "/r:$unityCore", "/r:$unityInput", "/r:$unityJson", "/r:$unityImgui", "/r:$unityText",
    (Join-Path $root 'src\SpeedMod\SpeedMod.cs'),
    (Join-Path $root 'src\SpeedMod\BgRuntime.cs')
) + $uiCapsuleRes)

Write-Host 'Auditing SpeedMod.dll references against Hearthstone Managed DLLs ...'
Add-Type -Path $cecil
$auditResolver = New-Object Mono.Cecil.DefaultAssemblyResolver
$auditResolver.AddSearchDirectory($managed)
$auditParams = New-Object Mono.Cecil.ReaderParameters
$auditParams.AssemblyResolver = $auditResolver
$auditAsm = [Mono.Cecil.AssemblyDefinition]::ReadAssembly("$dist\SpeedMod.dll", $auditParams)
try {
    $auditMissing = New-Object System.Collections.Generic.List[string]
    foreach ($tr in $auditAsm.MainModule.GetTypeReferences()) {
        if ($null -eq $tr.Resolve()) {
            $item = "MISSING TYPE: $($tr.FullName)"
            if (-not $auditMissing.Contains($item)) { $auditMissing.Add($item) }
        }
    }
    foreach ($td in $auditAsm.MainModule.Types) {
        foreach ($md in $td.Methods) {
            if (-not $md.HasBody) { continue }
            foreach ($ins in $md.Body.Instructions) {
                if ($ins.Operand -is [Mono.Cecil.MethodReference]) {
                    $mr = [Mono.Cecil.MethodReference]$ins.Operand
                    if ($mr.DeclaringType.Scope.Name -eq $auditAsm.MainModule.Name) { continue }
                    if ($null -eq $mr.Resolve()) {
                        $item = "MISSING METHOD ($($td.Name).$($md.Name)): $($mr.FullName)"
                        if (-not $auditMissing.Contains($item)) { $auditMissing.Add($item) }
                    }
                } elseif ($ins.Operand -is [Mono.Cecil.FieldReference]) {
                    $fr = [Mono.Cecil.FieldReference]$ins.Operand
                    if ($fr.DeclaringType.Scope.Name -eq $auditAsm.MainModule.Name) { continue }
                    if ($null -eq $fr.Resolve()) {
                        $item = "MISSING FIELD ($($td.Name).$($md.Name)): $($fr.FullName)"
                        if (-not $auditMissing.Contains($item)) { $auditMissing.Add($item) }
                    }
                }
            }
        }
    }
    if ($auditMissing.Count -gt 0) {
        $auditMissing | ForEach-Object { Write-Error $_ }
        throw "SpeedMod.dll references $($auditMissing.Count) member(s) stripped from Hearthstone Managed DLLs."
    }
    Write-Host 'SpeedMod.dll Managed audit: 0 missing references.'
} finally {
    $auditAsm.Dispose()
}

Write-Host 'Building SpeedModPatcher.exe ...'
Invoke-Csc -What 'SpeedModPatcher.exe' -Arguments @(
    '/nologo', '/target:exe', '/optimize+',
    "/out:$dist\SpeedModPatcher.exe",
    '/r:System.dll', '/r:System.Core.dll', "/r:$cecil",
    "/resource:$bgSeedRu,bgdata_ru.json.gz",
    "/resource:$bgSeedEn,bgdata_en.json.gz",
    $core,
    $loc,
    $updater,
    $bgDataCore,
    $casc,
    $assets,
    (Join-Path $root 'src\Patcher\Patcher.cs')
)

Write-Host 'Building SpeedModLauncher.exe ...'
# The launcher embeds SpeedMod.dll, Mono.Cecil.dll and the icon, so it can be
# distributed as one portable file. SpeedModPatcher.exe still needs its files.
Invoke-Csc -What 'SpeedModLauncher.exe' -Arguments (@(
    '/nologo', '/target:winexe', '/optimize+',
    "/out:$dist\SpeedModLauncher.exe",
    '/r:System.dll', '/r:System.Core.dll',
    '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll',
    "/r:$cecil",
    "/win32icon:$icon",
    "/resource:$icon,app.ico",
    "/resource:$dist\SpeedMod.dll,SpeedMod.dll",
    "/resource:$cecil,Mono.Cecil.dll",
    "/resource:$bgSeedRu,bgdata_ru.json.gz",
    "/resource:$bgSeedEn,bgdata_en.json.gz",
    $core,
    $loc,
    $updater,
    $bgDataCore,
    $casc,
    $assets,
    $darkControls,
    $bgBrowser,
    (Join-Path $root 'src\Launcher\Launcher.cs')
) + $uiLauncherRes)

Copy-Item $cecil (Join-Path $dist 'Mono.Cecil.dll') -Force

Write-Host ''
Write-Host 'Build complete:'
Get-ChildItem $dist -File | Select-Object Name, Length, LastWriteTime | Format-Table -AutoSize
