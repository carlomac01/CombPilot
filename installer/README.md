# Installer and distribution

`build/Build-Release.ps1` produces two kinds of distribution for each architecture (x64, ARM64):

| Artifact | Install method | Notes |
|---|---|---|
| `CombPilot-<ver>-<rid>-portable.zip` | `Install-CombPilot.ps1`, or extract manually | Self-contained (.NET and Windows App SDK). Per user, no admin rights, no certificate trust needed. |
| `CombPilot-<ver>-<rid>[-unsigned].msix` | Double-click, `Add-AppxPackage`, Intune or winget | Preferred for managed deployment. Must be signed by a certificate the device trusts. |

## Portable install, upgrade and uninstall

```powershell
# Install, or upgrade in place (settings and indexes in %LOCALAPPDATA%\CombPilot are kept)
.\Install-CombPilot.ps1 -ZipPath .\CombPilot-1.0.1-win-x64-portable.zip -ExpectedSha256 <hash from SHA256SUMS.txt>

# Uninstall (add -RemoveUserData to also delete settings, logs and the encrypted search indexes)
.\Install-CombPilot.ps1 -Uninstall
```

The script installs into `%LOCALAPPDATA%\Programs\CombPilot`, creates a Start menu shortcut and registers the app
in **Settings > Apps > Installed apps** for the current user (HKCU). **Uninstall** there runs the same script,
which refuses to remove the app while it is running and never deletes a folder it did not create.

## Windows setups that block new executables

Where Windows blocks new, unsigned executables (for example Smart App Control), use
`./build/Install-DevHost.ps1`. It installs a framework-dependent build into
`%LOCALAPPDATA%\Programs\CombPilot-DevHost` whose Start menu shortcut starts CombPilot through the signed `dotnet.exe`.
It needs the .NET 10 runtime and Windows App Runtime 2.6.5. Remove it with `-Uninstall`.

## Signing (release blocker)

Releases must be signed with the **project owner's production code-signing certificate** (for example an OV/EV
certificate or Azure Trusted Signing). Development or self-signed certificates must never be used for public
releases.

1. Set the `Publisher` attribute in `src/CombPilot.App/Package.appxmanifest` to the exact subject of the signing
   certificate. It is currently the placeholder `CN=CombPilot Development`.
2. Run `./build/Build-Release.ps1 -CertificateThumbprint <thumbprint> -TimestampUrl <CA timestamp URL>`.
3. Check the signatures with `Get-AuthenticodeSignature` before publishing.

## Supported platforms

- Windows 11, x64 and ARM64. The manifest minimum is Windows 10 2004 (10.0.19041), but Windows 10 is not tested.
- OCR needs at least one Windows OCR language (installed with most Windows display languages).
- The MSIX declares `runFullTrust` because CombPilot reads arbitrary user folders and opens documents and Explorer.
