# Development guide

## Prerequisites

- Windows 11 (x64 or ARM64) with at least one Windows OCR language (for the OCR tests)
- .NET SDK 10.0.403 or a later 10.0 feature band (`global.json`)
- Optional: Visual Studio 2026 with the *WinUI application development* workload

Everything else (Windows SDK build tools, MSIX tooling, CycloneDX) comes from NuGet or the local tool manifest
(`dotnet tool restore`).

## Repository layout

| Path | Contents |
|---|---|
| `src/CombPilot.Core` | Document reading, OCR, index, search (no UI) |
| `src/CombPilot.Presentation` | View models and UI service interfaces |
| `src/CombPilot.App` | WinUI 3 app |
| `tests/CombPilot.Tests` | Unit and integration tests (including real Windows OCR and DPAPI) |
| `tests/CombPilot.UiTests` | UI Automation end-to-end tests |
| `tools/AssetGenerator` | Generates the original icon and tile artwork |
| `build/` | Release, DevHost and inventory scripts |
| `installer/` | Portable installer |

## Build and test

```powershell
dotnet build CombPilot.slnx
dotnet test --project tests/CombPilot.Tests
```

Warnings are treated as errors, with .NET analysers at `latest-recommended`. Tests generate all their sample
documents (Office files, PDFs with and without a text layer, rendered images), so no real documents are needed.

### Windows setups that block new executables

Some Windows protections, such as Smart App Control or an application control rule for low-prevalence executables,
block freshly built, unsigned `.exe` files, including the test host and `CombPilot.exe`, with "Access is denied".
Do not turn the protection off. Instead:

```powershell
# Unit tests: run the test assembly through the signed dotnet host
dotnet build tests/CombPilot.Tests
dotnet exec tests/CombPilot.Tests/bin/Debug/net10.0-windows10.0.19041.0/CombPilot.Tests.dll

# App: build and start the framework-dependent DevHost flavour through dotnet.exe
./build/Start-DevHost.ps1

# Day-to-day use on such a setup: Start menu shortcut "CombPilot" (remove with -Uninstall)
./build/Install-DevHost.ps1
```

The DevHost flavour depends on the installed Windows App Runtime. By default it pins version 2.6.5; change this
with `-WindowsAppSdkVersion`. It builds into `artifacts/devhost` and is never shipped.

### UI automation tests

```powershell
./build/Start-DevHost.ps1 -NoStart
dotnet build tests/CombPilot.UiTests
dotnet exec tests/CombPilot.UiTests/bin/Debug/net10.0-windows10.0.19041.0/CombPilot.UiTests.dll
```

Each test starts the app with an isolated data folder (`COMBPILOT_DATA_DIR`) and a generated folder of sample
documents. Screenshots are saved to `artifacts/ui-screenshots`. The tests need an interactive desktop session.

### Testing against a real folder (opt-in)

```powershell
$env:COMBPILOT_TEST_FOLDER = '<folder>'; $env:COMBPILOT_TEST_PHRASE = '<phrase>'; $env:COMBPILOT_TEST_EXPECTED = '<file name>'
dotnet exec tests/CombPilot.Tests/bin/Debug/net10.0-windows10.0.19041.0/CombPilot.Tests.dll -method "*RealFolder*" -diagnostics

$env:COMBPILOT_UI_REAL_FOLDER = '<folder>'; $env:COMBPILOT_UI_REAL_PHRASE = '<phrase>'
dotnet exec tests/CombPilot.UiTests/bin/Debug/net10.0-windows10.0.19041.0/CombPilot.UiTests.dll -method "*RealFolder*" -diagnostics
```

The index is written to a temporary folder and deleted afterwards. The UI test's screenshots (`real-*.png`) can
show document text, so delete them after review and never commit them.

## Release

```powershell
./build/Build-Release.ps1                                          # CI and most devices
./build/Build-Release.ps1 -UseDotnetHost -RuntimeIdentifiers win-x64   # setups that block new executables (above)
```

The script builds and tests, audits dependencies for known vulnerabilities, and publishes self-contained builds.
It then builds the `.msi` and `Setup.exe` installers into `artifacts/release` (the release downloads), and portable
ZIPs, symbols, a CycloneDX SBOM and `SHA256SUMS.txt` into `artifacts/release-extras`. `./build/Test-Installers.ps1`
then installs, starts, upgrades and uninstalls the app on a PC where CombPilot is not installed (CI does this on
every push). Where Windows blocks new executables, it can also block reading the newly built native executable
for the device's own architecture, so build that architecture in CI. Releases are unsigned until the project
owner has a production certificate; see [installer/README.md](../installer/README.md).

## Regenerating artwork

```powershell
dotnet build tools/AssetGenerator
dotnet exec tools/AssetGenerator/bin/Debug/net10.0-windows/AssetGenerator.dll src/CombPilot.App/Assets installer/art
```

The second folder receives the installer artwork (`.msi` dialog and banner bitmaps, `Setup.exe` logo).

## Coding conventions

- Nullable reference types on. File-scoped namespaces. Apache-2.0 SPDX header in every source file.
- Business logic goes in Core, with tests. View models must not reference WinUI types.
- Treat every document as untrusted: bound sizes and time, and prohibit DTDs.
- Start processes with `ArgumentList` and never with a shell. Only hand indexed document types to the shell.
- Use `[LoggerMessage]` source-generated logging. Never log document text, search terms or secrets.
