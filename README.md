<div align="center"><a name="readme-top"></a>

<img src="src/CombPilot.App/Assets/AppIcon.png" width="112" alt="CombPilot icon">

<h1>CombPilot</h1>

Search **inside** every document in a folder, not just the file names.<br/>
PDF, Word, Excel, PowerPoint, text and scanned pages, all on your own PC.

[Download][releases-link] · [User guide][docs-guide] · [Changelog][changelog] · [Report a bug][issues-new] · [Request a feature][issues-new]

<!-- SHIELD GROUP -->

[![][licence-shield]][licence-link]
[![][platform-shield]][support-link]
[![][dotnet-shield]][dotnet-link]
[![][winui-shield]][winui-link]
[![][ci-shield]][ci-link]
<br/>
[![][privacy-shield]][privacy-link]
[![][ocr-shield]][feature-ocr-link]
[![][index-shield]][security-link]

![][image-banner]

</div>

![][image-band]

<details>
<summary><kbd>Table of contents</kbd></summary>

#### TOC

- [<img src="docs/images/icons/getting-started.svg" height="20" align="top" alt=""> Getting started](#getting-started)
- [<img src="docs/images/icons/features.svg" height="20" align="top" alt=""> Features](#features)
  - [`1` Search inside, not just file names](#1-search-inside-not-just-file-names)
  - [`2` Scanned pages and pictures too](#2-scanned-pages-and-pictures-too)
  - [`3` A fast, incremental index](#3-a-fast-incremental-index)
  - [`4` Private by design](#4-private-by-design)
  - [`5` At home on Windows 11](#5-at-home-on-windows-11)
  - [`6` Open about what is inside](#6-open-about-what-is-inside)
- [<img src="docs/images/icons/files.svg" height="20" align="top" alt=""> Supported files](#supported-files)
- [<img src="docs/images/icons/installation.svg" height="20" align="top" alt=""> Installation](#installation)
- [<img src="docs/images/icons/building.svg" height="20" align="top" alt=""> Building from source](#building-from-source)
- [<img src="docs/images/icons/documents.svg" height="20" align="top" alt=""> Project documents](#project-documents)
- [<img src="docs/images/icons/support.svg" height="20" align="top" alt=""> Support and warranty](#support-and-warranty)
- [<img src="docs/images/icons/licence.svg" height="20" align="top" alt=""> Licence and trademarks](#licence-and-trademarks)

####

<br/>

</details>

<a name="getting-started"></a>

## <img src="docs/images/icons/getting-started.svg" height="34" align="top" alt=""> Getting started

CombPilot is a Windows 11 app that reads the documents in a folder and lets you search their contents. It keeps an
encrypted index, so searches are instant, and it never sends anything over the internet.

1. Install CombPilot (see [Installation](#installation)) and start it from the Start menu.
2. Select **Choose folder…**, then **Index folder**. A few hundred letters take well under a minute; scanned
   documents take longer.
3. Type what you are looking for, for example `Phase 2 Review`, and press <kbd>Enter</kbd>.

> [!TIP]
> Press <kbd>Ctrl</kbd> + <kbd>F</kbd> to jump to the search box from anywhere on the search page, and <kbd>F5</kbd>
> to read new and changed documents. Put words in "quotes" to keep them together as a phrase.

Full instructions are in the [user guide][docs-guide].

<div align="right">

[![][back-to-top]](#readme-top)

</div>

<a name="features"></a>

## <img src="docs/images/icons/features.svg" height="34" align="top" alt=""> Features

### `1` Search inside, not just file names

![][image-feat-search]

Find a phrase in any document in the folder, and its subfolders if you like. Choose **Exact phrase**, **All of these
words** or **Any of these words**, then narrow it down with match case, whole words, file-name matching and a
file-type filter. Phrases are found even when a document breaks them across lines or pages.

Each result shows highlighted extracts for every match, with **Open**, **Show in folder**, **Copy path** and
**Export** to CSV.

<div align="right">

[![][back-to-top]](#readme-top)

</div>

### `2` Scanned pages and pictures too

![][image-feat-ocr]

CombPilot reads scanned documents and pictures with the text recognition built into Windows. That includes PDFs
without a text layer and Word documents that contain only a pasted picture. Recognition happens on your PC; no
image is uploaded anywhere.

> [!NOTE]
> Text recognition can misread poor scans. A document that does not appear in the results may still contain what
> you are looking for, and the folder summary tells you which files have no searchable text.

<div align="right">

[![][back-to-top]](#readme-top)

</div>

### `3` A fast, incremental index

The first index reads every document; after that, only new and changed files are read again. Indexing can be
stopped at any time and keeps the work already done.

Files that OneDrive keeps only in the cloud are downloaded by OneDrive as they are read, and CombPilot tells you if
OneDrive is not running.

<div align="right">

[![][back-to-top]](#readme-top)

</div>

### `4` Private by design

![][image-feat-privacy]

No account, no network connections and no telemetry. The index is encrypted for your Windows account with DPAPI,
searches are never saved, and the diagnostic logs record counts and errors only: never document text or what you
searched for. Delete the indexes from **Settings** at any time.

See [PRIVACY.md][privacy-link] and the [threat model][docs-threat-model].

<div align="right">

[![][back-to-top]](#readme-top)

</div>

### `5` At home on Windows 11

![][image-feat-themes]

Fluent design with Mica, light, dark and high-contrast themes, keyboard shortcuts, screen-reader labels and a layout
that adapts down to narrow windows.

<div align="right">

[![][back-to-top]](#readme-top)

</div>

### `6` Open about what is inside

![][image-feat-open-source]

The licence, notice, third-party notices, dependency list and privacy statement are all readable inside the app.
The release build also produces a CycloneDX SBOM and SHA-256 checksums.

<div align="right">

[![][back-to-top]](#readme-top)

</div>

<a name="supported-files"></a>

## <img src="docs/images/icons/files.svg" height="34" align="top" alt=""> Supported files

| Kind | Extensions |
|---|---|
| PDF | `.pdf`, including scanned PDFs (with text recognition) |
| Word | `.docx` `.docm` `.dotx`, and `.doc` as best effort |
| Excel | `.xlsx` `.xlsm` |
| PowerPoint | `.pptx` `.pptm` |
| Text and mail | `.txt` `.csv` `.rtf` `.eml` |
| Web and data | `.html` `.xml` |
| Pictures | `.png` `.jpg` `.jpeg` `.bmp` `.gif` `.tif` `.tiff`, read with text recognition |

<div align="right">

[![][back-to-top]](#readme-top)

</div>

<a name="installation"></a>

## <img src="docs/images/icons/installation.svg" height="34" align="top" alt=""> Installation

Download one installer from [Releases][releases-link] and double-click it. Most PCs need **x64**; pick **arm64**
only for an ARM-based PC (for example Snapdragon). You don't need administrator rights.

| Download | What it is |
|---|---|
| `CombPilot-<version>-x64-Setup.exe` / `-arm64-Setup.exe` | Setup window: Install, then Launch |
| `CombPilot-<version>-x64.msi` / `-arm64.msi` | Windows Installer package, for example for scripted installs (`msiexec /i <file> /qn`) |

Both install CombPilot for the current user into `%LOCALAPPDATA%\Programs\CombPilot`, add it to the Start menu and
to **Settings > Apps > Installed apps**, where you uninstall it. Installing a newer version upgrades in place and
keeps your settings and search indexes.

> [!IMPORTANT]
> The installers are not code-signed yet, so Windows SmartScreen may say "Windows protected your PC". Select
> **More info**, then **Run anyway**. GitHub shows a SHA-256 checksum next to each download, so you can check the
> file you got. See [installer/README.md][installer-readme] for details, including updating from 1.0.1.

<div align="right">

[![][back-to-top]](#readme-top)

</div>

<a name="building-from-source"></a>

## <img src="docs/images/icons/building.svg" height="34" align="top" alt=""> Building from source

Requires Windows 11 and the .NET 10 SDK (see `global.json`).

```powershell
dotnet build CombPilot.slnx
dotnet test --project tests/CombPilot.Tests
./build/Start-DevHost.ps1      # run the app
./build/Build-Release.ps1      # release artifacts, SBOM and checksums
```

The README pictures are generated too: `./build/Capture-Screenshots.ps1` drives the app over neutral demo documents,
and `./build/Render-ReadmeArt.ps1` frames the screenshots.

See [docs/DEVELOPMENT.md][docs-development] and [docs/ARCHITECTURE.md][docs-architecture].

<div align="right">

[![][back-to-top]](#readme-top)

</div>

<a name="project-documents"></a>

## <img src="docs/images/icons/documents.svg" height="34" align="top" alt=""> Project documents

| For | Documents |
|---|---|
| Using CombPilot | [User guide][docs-guide] · [Privacy][privacy-link] · [Changelog][changelog] |
| Working on it | [Architecture][docs-architecture] · [Development][docs-development] · [Contributing][contributing] |
| Security and licences | [Security][security-link] · [Threat model][docs-threat-model] · [Dependencies][dependencies] · [Third-party notices][third-party] |

<div align="right">

[![][back-to-top]](#readme-top)

</div>

<a name="support-and-warranty"></a>

## <img src="docs/images/icons/support.svg" height="34" align="top" alt=""> Support and warranty

CombPilot is free, open-source software maintained by one person in their spare time. It is provided **"as is",
without warranty of any kind**, as set out in sections 7 and 8 of the [Apache License 2.0][licence-link]. This does
not limit any rights you have under consumer law that cannot be excluded.

- **Status:** actively maintained.
- **Tested on:** Windows 11 (x64 and ARM64). Windows 10 may work but is not tested.
- **Help and bug reports:** open a [GitHub issue][issues-new]. Support is best effort, with no guaranteed response time.
- **Security issues:** report them privately, as described in [SECURITY.md][security-link].
- **Known limitations:** password-protected documents can't be read; text recognition accuracy depends on scan
  quality; pictures inside Excel and PowerPoint files aren't read.

<div align="right">

[![][back-to-top]](#readme-top)

</div>

<a name="licence-and-trademarks"></a>

## <img src="docs/images/icons/licence.svg" height="34" align="top" alt=""> Licence and trademarks

Copyright © 2026 Carlo Cunanan. Licensed under the [Apache License 2.0][licence-link] (SPDX: `Apache-2.0`). See
[NOTICE][notice] and [THIRD-PARTY-NOTICES.md][third-party] for third-party components.

CombPilot is an independent project and is not affiliated with, sponsored by or endorsed by Microsoft or Adobe.
Microsoft, Windows, Word, Excel, PowerPoint and OneDrive are trademarks of the Microsoft group of companies.

<div align="right">

[![][back-to-top]](#readme-top)

</div>

<!-- LINK GROUP -->

[back-to-top]: https://img.shields.io/badge/-back_to_top-1E2C3A?style=flat-square
[changelog]: CHANGELOG.md
[ci-link]: https://github.com/carlomac01/CombPilot/actions/workflows/ci.yml
[ci-shield]: https://img.shields.io/github/actions/workflow/status/carlomac01/CombPilot/ci.yml?branch=main&label=build&labelColor=1E2C3A&style=flat-square
[contributing]: CONTRIBUTING.md
[dependencies]: DEPENDENCIES.md
[docs-architecture]: docs/ARCHITECTURE.md
[docs-development]: docs/DEVELOPMENT.md
[docs-guide]: docs/USER-GUIDE.md
[docs-threat-model]: docs/THREAT-MODEL.md
[dotnet-link]: https://dotnet.microsoft.com/
[dotnet-shield]: https://img.shields.io/badge/.NET-10-3F6485?labelColor=1E2C3A&style=flat-square
[feature-ocr-link]: #2-scanned-pages-and-pictures-too
[image-band]: docs/images/band.png
[image-banner]: docs/images/banner.png
[image-feat-ocr]: docs/images/feature-ocr.png
[image-feat-open-source]: docs/images/feature-open-source.png
[image-feat-privacy]: docs/images/feature-privacy.png
[image-feat-search]: docs/images/feature-search.png
[image-feat-themes]: docs/images/feature-themes.png
[index-shield]: https://img.shields.io/badge/index-encrypted-A9BCCB?labelColor=1E2C3A&style=flat-square
[installer-readme]: installer/README.md
[issues-new]: https://github.com/carlomac01/CombPilot/issues/new
[licence-link]: LICENSE
[licence-shield]: https://img.shields.io/badge/licence-Apache--2.0-3F6485?labelColor=1E2C3A&style=flat-square
[notice]: NOTICE
[ocr-shield]: https://img.shields.io/badge/OCR-on_device-A9BCCB?labelColor=1E2C3A&style=flat-square
[platform-shield]: https://img.shields.io/badge/Windows_11-x64_|_ARM64-3F6485?labelColor=1E2C3A&style=flat-square
[releases-link]: https://github.com/carlomac01/CombPilot/releases/latest
[privacy-link]: PRIVACY.md
[privacy-shield]: https://img.shields.io/badge/telemetry-none-A9BCCB?labelColor=1E2C3A&style=flat-square
[security-link]: SECURITY.md
[support-link]: #support-and-warranty
[third-party]: THIRD-PARTY-NOTICES.md
[winui-link]: https://learn.microsoft.com/windows/apps/winui/winui3/
[winui-shield]: https://img.shields.io/badge/WinUI-3-3F6485?labelColor=1E2C3A&style=flat-square
