# Installer and distribution

`build/Build-Release.ps1` writes the release downloads to `artifacts\release`, two per architecture (x64, ARM64):

| Download | What it is |
|---|---|
| `CombPilot-<ver>-<arch>-Setup.exe` | A small Setup window (Install, then Launch) around the `.msi` below. Built from `installer/bundle`. |
| `CombPilot-<ver>-<arch>.msi` | A per-user Windows Installer package with its own short wizard. Built from `installer/msi`. |

Both are built with the [WiX Toolset](https://wixtoolset.org/) 7 (see DEPENDENCIES.md for its licence). Everything
else goes to `artifacts\release-extras` and is not uploaded to GitHub releases: the portable ZIPs, debug symbols,
the SBOM (which is also installed with the app, `CombPilot.sbom.cdx.json`), the vulnerability report, checksums
and, with `-Msix`, MSIX packages.

## What the installers do

- Install for the current user into `%LOCALAPPDATA%\Programs\CombPilot`. No administrator rights.
- Add a **CombPilot** Start menu shortcut and an entry in **Settings > Apps > Installed apps**, where Uninstall
  removes the program files, the shortcut and the entry.
- A newer version upgrades in place; an older one refuses to install over a newer one.
- Settings, logs and the encrypted search indexes in `%LOCALAPPDATA%\CombPilot` belong to the user. Install,
  upgrade and uninstall never touch them. Delete that folder by hand to remove them.

Scripted install and uninstall:

```powershell
msiexec /i CombPilot-1.0.2-x64.msi /qn
msiexec /x CombPilot-1.0.2-x64.msi /qn
.\CombPilot-1.0.2-x64-Setup.exe /quiet
.\CombPilot-1.0.2-x64-Setup.exe /uninstall /quiet
```

`build/Test-Installers.ps1` checks all of this (install, start, upgrade, uninstall, and the 1.0.1 check below)
on a PC without CombPilot. CI runs it on every push.

## Updating from 1.0.1

CombPilot 1.0.1 was installed with `Install-CombPilot.ps1` into the same folder. The installers detect that copy and
ask you to uninstall it first in **Settings > Apps > Installed apps**. Your settings and indexes are kept.

## Portable ZIP and Install-CombPilot.ps1

The portable ZIP (in `artifacts\release-extras`) is the same app without an installer. `Install-CombPilot.ps1`
installs it per user, and `build/Install-DevHost.ps1` uses it for the development build:

```powershell
.\Install-CombPilot.ps1 -ZipPath .\CombPilot-1.0.2-win-x64-portable.zip
.\Install-CombPilot.ps1 -Uninstall   # add -RemoveUserData to also delete settings, logs and indexes
```

Don't mix it with the `.msi` or `Setup.exe` on the same PC: they use the same folder.

## Windows setups that block new executables

Where Windows blocks new, unsigned executables (for example Smart App Control), use
`./build/Install-DevHost.ps1`. It installs a framework-dependent build into
`%LOCALAPPDATA%\Programs\CombPilot-DevHost` whose Start menu shortcut starts CombPilot through the signed `dotnet.exe`.
It needs the .NET 10 runtime and Windows App Runtime 2.6.5. Remove it with `-Uninstall`.

## Signing

Releases are currently unsigned, so Windows SmartScreen warns before the first run ("More info", then "Run anyway").
To sign them, use the **project owner's production code-signing certificate** (for example an OV/EV certificate or
Azure Trusted Signing). Development or self-signed certificates must never be used for public releases.

1. For MSIX only: set the `Publisher` attribute in `src/CombPilot.App/Package.appxmanifest` to the exact subject of
   the signing certificate. It is currently the placeholder `CN=CombPilot Development`.
2. Run `./build/Build-Release.ps1 -CertificateThumbprint <thumbprint> -TimestampUrl <CA timestamp URL>`. It signs the
   app binaries, each `.msi`, the `Setup.exe` engine and the finished `Setup.exe` (WiX signing targets in
   `installer/Installer.props`).
3. Check the signatures with `Get-AuthenticodeSignature` before publishing.

## Supported platforms

- Windows 11, x64 and ARM64. The minimum is Windows 10 2004 (10.0.19041), but Windows 10 is not tested.
- OCR needs at least one Windows OCR language (installed with most Windows display languages).
- The optional MSIX declares `runFullTrust` because CombPilot reads arbitrary user folders and opens documents and
  Explorer.
