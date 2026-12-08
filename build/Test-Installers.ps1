# Copyright (c) 2026 Carlo Cunanan.
# SPDX-License-Identifier: Apache-2.0
<#
.SYNOPSIS
    Installs, starts, upgrades and uninstalls CombPilot with the release installers, and checks each step.

.DESCRIPTION
    Run after build/Build-Release.ps1, on a PC (or CI runner) where CombPilot is not installed. Checks:
      1. The .msi refuses to install over a copy installed by Install-CombPilot.ps1.
      2. The .msi installs per user: program files, Start menu shortcut, Installed apps entry.
      3. CombPilot starts from the installed folder and keeps running.
      4. A newer .msi upgrades in place, leaving one Installed apps entry.
      5. Uninstall removes the program, shortcut and entry, and keeps the user's data folder.
      6. Setup.exe installs and uninstalls the same way.
    Windows Installer logs are written to artifacts\installer-test.
#>
[CmdletBinding()]
param(
    [ValidateSet('x64', 'arm64')]
    [string]$Architecture = $(if ($env:PROCESSOR_ARCHITECTURE -eq 'ARM64') { 'arm64' } else { 'x64' })
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$release = Join-Path $root 'artifacts\release'
$logs = Join-Path $root 'artifacts\installer-test'
$installDir = Join-Path $env:LOCALAPPDATA 'Programs\CombPilot'
$shortcut = Join-Path ([Environment]::GetFolderPath('Programs')) 'CombPilot.lnk'
$dataDir = Join-Path $env:LOCALAPPDATA 'CombPilot'
$scriptInstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\CombPilot'

[xml]$props = Get-Content (Join-Path $root 'Directory.Build.props')
$version = ($props.Project.PropertyGroup | Where-Object { $_.Version } | Select-Object -First 1).Version
$msi = Join-Path $release "CombPilot-$version-$Architecture.msi"
$setup = Join-Path $release "CombPilot-$version-$Architecture-Setup.exe"
foreach ($file in $msi, $setup) { if (-not (Test-Path $file)) { throw "Missing $file. Run build/Build-Release.ps1 first." } }

if ((Test-Path $installDir) -or (Test-Path $scriptInstallKey)) {
    throw "CombPilot is already installed on this PC ($installDir). This test only runs where it is not installed."
}

New-Item -ItemType Directory -Path $logs -Force | Out-Null

function Assert-That([bool]$Condition, [string]$Message) {
    if (-not $Condition) { throw "FAILED: $Message" }
    Write-Host "  ok: $Message" -ForegroundColor Green
}

function Invoke-Msiexec([string[]]$Arguments, [string]$Log) {
    $process = Start-Process msiexec.exe -ArgumentList ($Arguments + @('/qn', '/norestart', '/l*v', "`"$(Join-Path $logs $Log)`"")) -Wait -PassThru
    $process.ExitCode
}

function Invoke-Setup([string[]]$Arguments, [string]$Log) {
    $process = Start-Process $setup -ArgumentList ($Arguments + @('/quiet', '/norestart', '/log', "`"$(Join-Path $logs $Log)`"")) -Wait -PassThru
    $process.ExitCode
}

function Get-InstalledEntries {
    # Installed apps lists two sources for the current user: the uninstall key (Setup.exe and script installs) and
    # Windows Installer's per-user product data (.msi installs). Entries marked SystemComponent are hidden.
    $sid = [System.Security.Principal.WindowsIdentity]::GetCurrent().User.Value
    $keys = @(Get-ChildItem 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall' -ErrorAction SilentlyContinue)
    $products = "HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Installer\UserData\$sid\Products"
    if (Test-Path $products) {
        $keys += @(Get-ChildItem $products | ForEach-Object { Get-Item (Join-Path $_.PSPath 'InstallProperties') -ErrorAction SilentlyContinue })
    }
    @($keys | Where-Object { $_ } | ForEach-Object { Get-ItemProperty $_.PSPath } |
        Where-Object { $_.DisplayName -eq 'CombPilot' -and $_.SystemComponent -ne 1 })
}

function Assert-Installed([string]$ExpectedVersion) {
    Assert-That (Test-Path (Join-Path $installDir 'CombPilot.exe')) "CombPilot.exe is in $installDir"
    Assert-That (Test-Path (Join-Path $installDir 'CombPilot.sbom.cdx.json')) 'the SBOM is installed with the app'
    Assert-That (Test-Path $shortcut) 'the Start menu shortcut exists'
    $entries = Get-InstalledEntries
    Assert-That ($entries.Count -eq 1) "exactly one Installed apps entry (found $($entries.Count))"
    Assert-That ($entries[0].DisplayVersion -like "$ExpectedVersion*") "Installed apps shows version $ExpectedVersion (shows $($entries[0].DisplayVersion))"
    Assert-That ($entries[0].Publisher -eq 'Carlo Cunanan') 'Installed apps shows the publisher'
}

function Assert-Removed {
    Assert-That (-not (Test-Path (Join-Path $installDir 'CombPilot.exe'))) 'the program files are removed'
    Assert-That (-not (Test-Path $shortcut)) 'the Start menu shortcut is removed'
    Assert-That ((Get-InstalledEntries).Count -eq 0) 'the Installed apps entry is removed'
}

Write-Host '==> The .msi refuses to mix with a script-installed copy' -ForegroundColor Cyan
New-Item -Path $scriptInstallKey -Force | Out-Null
New-ItemProperty -Path $scriptInstallKey -Name UninstallString -Value 'test' -Force | Out-Null
try {
    $code = Invoke-Msiexec @('/i', "`"$msi`"") 'blocked.log'
    Assert-That ($code -eq 1603) "install is refused (exit code $code)"
    Assert-That (-not (Test-Path $installDir)) 'nothing was installed'
}
finally {
    Remove-Item -Path $scriptInstallKey -Recurse -Force
}

Write-Host '==> Install the .msi' -ForegroundColor Cyan
$code = Invoke-Msiexec @('/i', "`"$msi`"") 'install.log'
Assert-That ($code -eq 0) "msiexec exit code is 0 (was $code)"
Assert-Installed $version

Write-Host '==> Start CombPilot' -ForegroundColor Cyan
$app = Start-Process (Join-Path $installDir 'CombPilot.exe') -PassThru
Start-Sleep -Seconds 20
$app.Refresh()
Assert-That (-not $app.HasExited) 'CombPilot is still running after 20 seconds'
Stop-Process -Id $app.Id -Force
Start-Sleep -Seconds 2
Assert-That (Test-Path $dataDir) "CombPilot created its data folder ($dataDir)"

Write-Host '==> Upgrade to a newer .msi' -ForegroundColor Cyan
$parts = $version.Split('.')
$newer = '{0}.{1}.{2}' -f $parts[0], $parts[1], ([int]$parts[2] + 1)
$upgradeOut = Join-Path $root 'artifacts\installer-test\upgrade'
# Separate intermediate folder and no incremental build, so nothing is reused from the release build.
& dotnet build (Join-Path $root 'installer\msi\CombPilot.Msi.wixproj') -c Release --nologo -v:minimal --no-incremental `
    "-p:InstallerPlatform=$Architecture" "-p:Version=$newer" "-p:OutputPath=$upgradeOut/" `
    '-p:IntermediateOutputPath=obj\upgrade-test/' `
    "-p:AppPublishDir=$(Join-Path $root "artifacts\publish\win-$Architecture")"
if ($LASTEXITCODE -ne 0) { throw "Building the upgrade .msi failed with exit code $LASTEXITCODE." }
$newerMsi = Join-Path $upgradeOut "CombPilot-$newer-$Architecture.msi"
$code = Invoke-Msiexec @('/i', "`"$newerMsi`"") 'upgrade.log'
Assert-That ($code -eq 0) "upgrade exit code is 0 (was $code)"
Assert-Installed $newer

Write-Host '==> Uninstall' -ForegroundColor Cyan
$code = Invoke-Msiexec @('/x', "`"$newerMsi`"") 'uninstall.log'
Assert-That ($code -eq 0) "uninstall exit code is 0 (was $code)"
Assert-Removed
Assert-That (Test-Path $dataDir) 'the user data folder is kept'

Write-Host '==> Setup.exe install and uninstall' -ForegroundColor Cyan
$code = Invoke-Setup @() 'setup-install.log'
Assert-That ($code -eq 0) "Setup.exe exit code is 0 (was $code)"
Assert-Installed $version
$code = Invoke-Setup @('/uninstall') 'setup-uninstall.log'
Assert-That ($code -eq 0) "Setup.exe /uninstall exit code is 0 (was $code)"
Assert-Removed

Write-Host 'All installer checks passed.' -ForegroundColor Green
