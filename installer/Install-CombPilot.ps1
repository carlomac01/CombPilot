# Copyright (c) 2026 Carlo Cunanan.
# SPDX-License-Identifier: Apache-2.0
<#
.SYNOPSIS
    Installs, upgrades or removes the portable build of CombPilot for the current user (no administrator rights).

.DESCRIPTION
    Install: extracts the portable ZIP to %LOCALAPPDATA%\Programs\CombPilot (replacing any previous version),
    creates a Start menu shortcut, and registers CombPilot in Settings > Apps > Installed apps (per user, under
    HKCU) with its version, publisher, install date, size and an Uninstall command.
    User data in %LOCALAPPDATA%\CombPilot is kept across upgrades.

    Uninstall: removes the program folder, shortcut and Installed apps entry. Add -RemoveUserData to also delete
    settings, logs and the encrypted search indexes. Settings > Apps > Uninstall runs this same script.

.EXAMPLE
    .\Install-CombPilot.ps1 -ZipPath .\CombPilot-1.0.1-win-x64-portable.zip

.EXAMPLE
    .\Install-CombPilot.ps1 -Uninstall -RemoveUserData
#>
[CmdletBinding(DefaultParameterSetName = 'Install', SupportsShouldProcess)]
param(
    [Parameter(Mandatory, ParameterSetName = 'Install')]
    [string]$ZipPath,

    [Parameter(Mandatory, ParameterSetName = 'Uninstall')]
    [switch]$Uninstall,

    [Parameter(ParameterSetName = 'Uninstall')]
    [switch]$RemoveUserData,

    # Report uninstall errors in a dialog (used by the Settings > Apps uninstall command).
    [Parameter(ParameterSetName = 'Uninstall')]
    [switch]$ShowMessages,

    [string]$InstallRoot = (Join-Path $env:LOCALAPPDATA 'Programs\CombPilot'),
    [string]$ShortcutFolder = [Environment]::GetFolderPath('Programs'),
    [string]$ExpectedSha256,

    # Name shown as the publisher in Settings > Apps > Installed apps.
    [string]$Publisher = 'Carlo Cunanan',

    # Development builds only: start CombPilot.dll through the signed dotnet host instead of CombPilot.exe.
    [Parameter(ParameterSetName = 'Install')]
    [switch]$LaunchViaDotnet
)

$ErrorActionPreference = 'Stop'
$InstallRoot = [System.IO.Path]::GetFullPath($InstallRoot)
$shortcut = Join-Path $ShortcutFolder 'CombPilot.lnk'
$marker = Join-Path $InstallRoot '.combpilot-install'
$uninstallScript = Join-Path $InstallRoot 'Uninstall-CombPilot.ps1'
# One Installed apps entry per install folder, so a portable and a development copy never overwrite each other.
$registryKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\' + (Split-Path $InstallRoot -Leaf)

function Assert-NotRunning {
    # Match only the app itself: CombPilot.exe from this folder, or dotnet.exe hosting this folder's CombPilot.dll.
    $dll = Join-Path $InstallRoot 'CombPilot.dll'
    $running = Get-CimInstance Win32_Process -Filter "Name = 'CombPilot.exe' OR Name = 'dotnet.exe'" -ErrorAction SilentlyContinue |
        Where-Object { $_.ProcessId -ne $PID -and ($_.ExecutablePath -like "$InstallRoot\*" -or $_.CommandLine -like "*$dll*") }
    if ($running) { throw 'Close CombPilot before installing or uninstalling.' }
}

function Remove-ProgramFolder {
    if (Test-Path -LiteralPath $InstallRoot) {
        # Only delete a folder this script created, never an arbitrary path passed by mistake.
        if (-not (Test-Path -LiteralPath $marker)) { throw "$InstallRoot was not created by this installer; not removing it." }
        Remove-Item -LiteralPath $InstallRoot -Recurse -Force
    }
}

if ($Uninstall) {
    if ($ShowMessages) {
        # Started from Settings > Apps, where a console message would vanish: report problems in a dialog.
        trap {
            Add-Type -AssemblyName PresentationFramework
            [void][System.Windows.MessageBox]::Show($_.Exception.Message, 'Uninstall CombPilot', 'OK', 'Warning')
            exit 1
        }
    }

    if ($PSCmdlet.ShouldProcess($InstallRoot, 'Uninstall CombPilot')) {
        Assert-NotRunning
        Remove-ProgramFolder
        if (Test-Path -LiteralPath $shortcut) { Remove-Item -LiteralPath $shortcut -Force }
        if (Test-Path -LiteralPath $registryKey) { Remove-Item -LiteralPath $registryKey -Recurse -Force }
        if ($RemoveUserData) {
            $data = Join-Path $env:LOCALAPPDATA 'CombPilot'
            if (Test-Path -LiteralPath $data) { Remove-Item -LiteralPath $data -Recurse -Force }
        }
        Write-Output 'CombPilot was removed.'
    }
    return
}

$zip = (Resolve-Path -LiteralPath $ZipPath).Path
if ($ExpectedSha256) {
    $actual = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash
    if ($actual -ne $ExpectedSha256.ToUpperInvariant()) { throw "SHA-256 mismatch: expected $ExpectedSha256, got $actual." }
}

if ($PSCmdlet.ShouldProcess($InstallRoot, 'Install CombPilot')) {
    Assert-NotRunning
    $staging = "$InstallRoot.new"
    if (Test-Path -LiteralPath $staging) { Remove-Item -LiteralPath $staging -Recurse -Force }
    Expand-Archive -LiteralPath $zip -DestinationPath $staging
    $entryFile = if ($LaunchViaDotnet) { 'CombPilot.dll' } else { 'CombPilot.exe' }
    if (-not (Test-Path -LiteralPath (Join-Path $staging $entryFile))) {
        Remove-Item -LiteralPath $staging -Recurse -Force
        throw "The archive does not contain $entryFile."
    }

    Set-Content -LiteralPath (Join-Path $staging '.combpilot-install') -Value (Get-Date -Format o)
    # Keep a copy of this script inside the install folder so Settings > Apps can run the uninstall.
    Copy-Item -LiteralPath $PSCommandPath -Destination (Join-Path $staging 'Uninstall-CombPilot.ps1')
    Remove-ProgramFolder
    Move-Item -LiteralPath $staging -Destination $InstallRoot

    # Start menu shortcut.
    $icon = Join-Path $InstallRoot 'Assets\AppIcon.ico'
    New-Item -ItemType Directory -Path $ShortcutFolder -Force | Out-Null
    $shell = New-Object -ComObject WScript.Shell
    $link = $shell.CreateShortcut($shortcut)
    if ($LaunchViaDotnet) {
        $link.TargetPath = (Get-Command dotnet -CommandType Application | Select-Object -First 1).Source
        $link.Arguments = "exec `"$(Join-Path $InstallRoot 'CombPilot.dll')`""
        $link.WindowStyle = 7   # Start minimised; the app detaches from the host console immediately.
    }
    else {
        $link.TargetPath = Join-Path $InstallRoot 'CombPilot.exe'
    }
    $link.WorkingDirectory = $InstallRoot
    $link.IconLocation = "$icon,0"
    $link.Description = 'Search inside documents'
    $link.Save()

    # Settings > Apps > Installed apps registration (per user; no administrator rights needed).
    $fileVersion = (Get-Item -LiteralPath (Join-Path $InstallRoot 'CombPilot.dll')).VersionInfo.FileVersion
    $version = ([version]$fileVersion).ToString(3)
    $sizeKb = [int][math]::Ceiling(((Get-ChildItem -LiteralPath $InstallRoot -Recurse -File | Measure-Object Length -Sum).Sum) / 1KB)
    $powershell = Join-Path $env:SystemRoot 'System32\WindowsPowerShell\v1.0\powershell.exe'
    $uninstallCommand = "`"$powershell`" -NoProfile -ExecutionPolicy Bypass -File `"$uninstallScript`" -Uninstall -ShowMessages -InstallRoot `"$InstallRoot`" -ShortcutFolder `"$ShortcutFolder`""

    New-Item -Path $registryKey -Force | Out-Null
    $values = [ordered]@{
        DisplayName     = 'CombPilot'
        DisplayVersion  = $version
        Publisher       = $Publisher
        InstallDate     = (Get-Date -Format 'yyyyMMdd')
        InstallLocation = $InstallRoot
        DisplayIcon     = $icon
        UninstallString = $uninstallCommand
        Comments        = 'Search inside documents'
    }
    foreach ($name in $values.Keys) {
        New-ItemProperty -Path $registryKey -Name $name -Value $values[$name] -PropertyType String -Force | Out-Null
    }
    foreach ($name in 'NoModify', 'NoRepair') {
        New-ItemProperty -Path $registryKey -Name $name -Value 1 -PropertyType DWord -Force | Out-Null
    }
    New-ItemProperty -Path $registryKey -Name EstimatedSize -Value $sizeKb -PropertyType DWord -Force | Out-Null

    Write-Output "CombPilot $version was installed to $InstallRoot."
}
