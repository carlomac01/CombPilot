# Dependency and licence inventory

Last reviewed: 2026-12-08, for CombPilot 1.0.1 with the Unreleased dependency updates. Regenerate the raw data
with `build/Get-DependencyInventory.ps1` after any package change. The machine-readable SBOM is produced by
`build/Build-Release.ps1` (`artifacts/release/CombPilot.sbom.cdx.json`, CycloneDX).

Key:
- **Ships** means the component is redistributed in binary releases.
- **Build** means it is used only at build time.
- **Test** means it is used only by test projects and is never distributed.
- **Verified** means the licence was checked against the licence file inside the package or the upstream
  repository, not only against NuGet metadata.

## Application (src/CombPilot.App and libraries)

| Package | Version | Direct | Use | Licence (SPDX) | Verified | Compatible with Apache-2.0 | Notes |
|---|---|---|---|---|---|---|---|
| PdfPig | 0.1.16 | Yes (Core) | Ships | Apache-2.0 | Yes: NuGet expression; upstream `LICENSE` at commit a7bb356 is Apache-2.0; embedded resources inspected (see below) | Yes | PDF text extraction. No NuGet dependencies. Pre-1.0 version number, but the stable (non-prerelease) release line used widely (40M+ downloads). |
| CommunityToolkit.Mvvm | 8.4.2 | Yes | Ships | MIT | NuGet expression; upstream repo CommunityToolkit/dotnet | Yes | MVVM source generators |
| Markdig | 1.6.0 | Yes | Ships | BSD-2-Clause | Yes: upstream `license.txt` (xoofx/markdig), Copyright (c) 2016-2026 Alexandre Mutel | Yes, with notice | Renders the shipped documents in the About viewer; HTML rendering disabled; no dependencies on .NET 10. Added 2026-11-12. |
| Microsoft.Extensions.DependencyInjection | 11.0.0 | Yes | Ships | MIT | NuGet expression; dotnet/runtime | Yes | |
| Microsoft.Extensions.DependencyInjection.Abstractions | 11.0.0 | No | Ships | MIT | as above | Yes | |
| Microsoft.Extensions.Logging | 11.0.0 | Yes | Ships | MIT | as above | Yes | |
| Microsoft.Extensions.Logging.Abstractions | 11.0.0 | Yes | Ships | MIT | as above | Yes | |
| Microsoft.Extensions.Options | 11.0.0 | No | Ships | MIT | as above | Yes | |
| Microsoft.Extensions.Primitives | 11.0.0 | No | Ships | MIT | as above | Yes | |
| System.Diagnostics.DiagnosticSource | 11.0.0 | No | Ships | MIT | as above | Yes | Pulled in by Microsoft.Extensions.Logging 11 |
| Microsoft.WindowsAppSDK.WinUI | 2.6.5 | Yes | Ships | LicenseRef-Microsoft-WindowsAppSDK | Yes: `license.txt` in package | Accepted by the project owner | Proprietary Microsoft terms; redistribution permitted under s.3 with conditions |
| Microsoft.WindowsAppSDK.Foundation | 2.6.5 | No | Ships | LicenseRef-Microsoft-WindowsAppSDK | Yes | as above | |
| Microsoft.WindowsAppSDK.InteractiveExperiences | 2.6.5 | No | Ships | LicenseRef-Microsoft-WindowsAppSDK | Yes | as above | |
| Microsoft.WindowsAppSDK.Base | 2.6.5 | No | Build | LicenseRef-Microsoft-WindowsAppSDK | Yes | Build-only | MSBuild targets |
| Microsoft.Web.WebView2 | 1.0.3719.77 | No | Ships (WebView2Loader.dll) | BSD-3-Clause-style (Microsoft) | Yes: `LICENSE.txt` in package | Yes, with notice | Pulled in by WinUI; CombPilot does not use WebView2 |
| Microsoft.Windows.SDK.BuildTools | 10.0.28000.3231 | Yes | Build | LicenseRef-Microsoft-WindowsSDK | URL only | Build-only | |
| Microsoft.Windows.SDK.BuildTools.MSIX | 1.7.251221100 | No | Build | LicenseRef-Microsoft-WindowsSDK | `sdk_license.txt` in package | Build-only | |
| Microsoft.Windows.SDK.NET.Ref (Microsoft.Windows.SDK.NET.dll) | 10.0.19041.57 | Implicit (.NET SDK) | Ships | LicenseRef-Microsoft-WindowsSDK | URL only | Redistributable projection; review recommended | Added by the .NET SDK for `-windows10.0.x` targets; provides the Windows OCR, PDF and DPAPI APIs |
| Microsoft.NETCore.App runtime pack | 10.0.14 | Implicit | Ships (self-contained) | MIT | Yes: `LICENSE.TXT`, `THIRD-PARTY-NOTICES.TXT` in pack | Yes | Copied into `licenses/dotnet` |
| Microsoft.WindowsAppSDK.Runtime | 2.6.5 | DevHost flavour only | Never shipped | LicenseRef-Microsoft-WindowsAppSDK | Yes | n/a | Local use only (docs/DEVELOPMENT.md) |

### Data embedded in PdfPig (inspected 2026-11-06)

| Resource | Count | Copyright | Licence | Obligation |
|---|---|---|---|---|
| Adobe CMaps (`UglyToad.PdfPig.Resources.CMap.*`) | 92 | Adobe Systems Incorporated, 1990-2009 | BSD-3-Clause (header in each file) | Reproduce notice — done in THIRD-PARTY-NOTICES.md |
| Adobe Glyph List, ZapfDingbats list | 2 | Adobe Systems Incorporated | BSD-3-Clause | as above |
| "additional" glyph list | 1 | The Apache Software Foundation (Apache PDFBox) | Apache-2.0 | Attribution — done in NOTICE and THIRD-PARTY-NOTICES.md |
| Core 14 AFM font metrics + `MustRead.html` | 14 + 1 | Adobe Systems Incorporated | Adobe AFM terms (use, copy, distribute for any purpose; keep notices; ship with MustRead) | Met: unmodified and shipped together inside the DLL; terms reproduced |
| `sRGB2014.icc` | 1 | International Color Consortium, 2015 | ICC: "may be copied, distributed, embedded, made, used, and sold without restriction" (verified at color.org/profiles2.xalter) | None beyond keeping the profile unaltered |

## Tests (tests/*) – never distributed

| Package | Version | Licence | Notes |
|---|---|---|---|
| xunit.v3 (+ assert, common, core.mtp-v2, extensibility.core, mtp-v2, runner.common, runner.inproc.console) | 4.0.4 | Apache-2.0 | Test framework |
| xunit.analyzers | 2.4.0 | Apache-2.0 | |
| Microsoft.Testing.Platform (+ MSBuild, TrxReport.Abstractions) | 2.5.3 | MIT | Test host |
| Microsoft.Testing.Extensions.Telemetry | 2.5.3 | MIT | Test-host telemetry; opt out with `TESTINGPLATFORM_TELEMETRY_OPTOUT=1` (set in CI) |
| Microsoft.ApplicationInsights | 2.23.0 | MIT | Transitive dependency of the telemetry extension |
| Microsoft.Bcl.AsyncInterfaces | 6.0.0 | MIT | |
| Microsoft.Win32.Registry | 5.0.0 | MIT | |
| System.Security.AccessControl | 6.0.1 | MIT | |
| PdfPig | 0.1.16 | Apache-2.0 | Also used by tests to generate sample PDFs |

## Build tools

| Tool | Version | Licence | Use |
|---|---|---|---|
| .NET SDK | 10.0.403 (global.json, roll-forward latestFeature) | MIT | Build |
| CycloneDX (.NET tool) | 6.3.1 | Apache-2.0 | SBOM generation (`dotnet-tools.json`) |
| tools/AssetGenerator (this repository) | – | Apache-2.0 | Generates original artwork using WPF (part of .NET) |
| WixToolset.Sdk (MSBuild SDK) | 7.0.1 | MS-RL; binaries under the WiX Open Source Maintenance Fee EULA (`OSMFEULA.txt` in package) | Builds the `.msi` and `Setup.exe` installers (`installer/`) |
| WixToolset.UI.wixext | 7.0.1 | as above | Standard `.msi` dialogs. The dialog definitions ship inside the `.msi` (see THIRD-PARTY-NOTICES.md) |
| WixToolset.BootstrapperApplications.wixext | 7.0.1 | as above | Standard Setup window. It and the Burn engine ship inside `Setup.exe` (see THIRD-PARTY-NOTICES.md) |

**WiX licence decision (2026-12-08).** WiX 7 builds only after its Open Source Maintenance Fee EULA is accepted
(`AcceptEula=wix7` in `installer/Installer.props`). The project owner accepted it on 2026-12-08. The fee applies only
to users with annual gross revenue of US$10,000 or more from revenue-generating use; CombPilot is free and earns no
revenue. The EULA allows redistribution of the WiX parts under MS-RL with its notices, which THIRD-PARTY-NOTICES.md
carries. Reassess if the project ever earns revenue.

## Windows features used at run time (part of Windows, not distributed)

| Feature | Namespace | Purpose |
|---|---|---|
| Windows OCR | `Windows.Media.Ocr` | Text recognition for scanned PDFs, pictures and picture-only Word documents |
| PDF rendering | `Windows.Data.Pdf` | Renders scanned PDF pages for OCR |
| Imaging | `Windows.Graphics.Imaging` | Decodes images for OCR |
| Data Protection (DPAPI) | `Windows.Security.Cryptography.DataProtection` | Encrypts the search index for the current user |

## Vulnerability audit

`NuGetAudit` runs on every restore (mode `all`, level `low`; warnings are errors). `build/Build-Release.ps1` and CI
also run `dotnet list package --vulnerable --include-transitive` and fail on any finding. Result on 2026-12-08: no
known vulnerable packages.
