# Copyright (c) 2026 Carlo Cunanan.
# SPDX-License-Identifier: Apache-2.0
<#
.SYNOPSIS
    Produces a verified CombPilot release: build, tests, dependency audit, publish, installers, SBOM and checksums.

.DESCRIPTION
    Steps (any failure stops the script):
      1. Restore and build the solution in Release (warnings are errors).
      2. Run the unit and integration tests.
      3. Fail on any known-vulnerable direct or transitive NuGet package.
      4. Generate a CycloneDX SBOM. It ships inside the app folder.
      5. Publish CombPilot self-contained (.NET and Windows App SDK) for each runtime.
      6. Build the installers for each runtime: a per-user .msi and a Setup.exe around it (installer/).
      7. Write SHA-256 checksums.

    artifacts\release holds what is uploaded to a GitHub release: only the installers.
    artifacts\release-extras holds the rest: portable ZIPs, symbols, the SBOM, the vulnerability report, test
    results, checksums and, with -Msix, MSIX packages.

    Packages are NOT signed unless -CertificateThumbprint is given. Never sign with a development certificate.

.PARAMETER UseDotnetHost
    Run tests with 'dotnet exec' instead of 'dotnet test' (for Windows setups that block new, unsigned .exe files).

.PARAMETER Msix
    Also build an MSIX per runtime. Only useful once releases are signed with a trusted certificate.

.PARAMETER CertificateThumbprint
    Optional. Thumbprint of the project owner's production code-signing certificate in Cert:\CurrentUser\My.
    When supplied, CombPilot binaries, the .msi files, the Setup.exe files and any MSIX are signed.
    The MSIX manifest Publisher must equal the certificate subject.

.PARAMETER TimestampUrl
    RFC 3161 timestamp server of the certificate authority. Required with -CertificateThumbprint.
#>
[CmdletBinding()]
param(
    [string[]]$RuntimeIdentifiers = @('win-x64', 'win-arm64'),
    [switch]$SkipTests,
    [switch]$Msix,
    [switch]$UseDotnetHost,
    [string]$CertificateThumbprint,
    [string]$TimestampUrl
)

if ($CertificateThumbprint -and -not $TimestampUrl) { throw '-TimestampUrl is required when signing.' }

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$solution = Join-Path $root 'CombPilot.slnx'
$appProject = Join-Path $root 'src\CombPilot.App\CombPilot.App.csproj'
$msiProject = Join-Path $root 'installer\msi\CombPilot.Msi.wixproj'
$setupProject = Join-Path $root 'installer\bundle\CombPilot.Setup.wixproj'
$release = Join-Path $root 'artifacts\release'
$extras = Join-Path $root 'artifacts\release-extras'
$publishRoot = Join-Path $root 'artifacts\publish'
$installerRoot = Join-Path $root 'artifacts\installer'
$sbomName = 'CombPilot.sbom.cdx.json'

function Invoke-Step([string]$Name, [scriptblock]$Action) {
    Write-Host "==> $Name" -ForegroundColor Cyan
    & $Action
    if ($LASTEXITCODE -and $LASTEXITCODE -ne 0) { throw "$Name failed with exit code $LASTEXITCODE." }
}

function Get-SignTool {
    $arch = if ($env:PROCESSOR_ARCHITECTURE -eq 'ARM64') { 'arm64' } else { 'x64' }
    $signtool = Get-ChildItem (Join-Path $env:USERPROFILE '.nuget\packages\microsoft.windows.sdk.buildtools') -Recurse -Filter 'signtool.exe' |
        Where-Object { $_.Directory.Name -eq $arch } | Sort-Object FullName -Descending | Select-Object -First 1
    if (-not $signtool) { throw 'signtool.exe not found (restore Microsoft.Windows.SDK.BuildTools first).' }
    $signtool.FullName
}

function Invoke-Sign([string[]]$Files) {
    if (-not $CertificateThumbprint) { return }
    & (Get-SignTool) sign /sha1 $CertificateThumbprint /fd SHA256 /tr $TimestampUrl /td SHA256 /s My $Files
    if ($LASTEXITCODE -ne 0) { throw "Signing failed with exit code $LASTEXITCODE." }
}

[xml]$props = Get-Content (Join-Path $root 'Directory.Build.props')
$version = ($props.Project.PropertyGroup | Where-Object { $_.Version } | Select-Object -First 1).Version
if (-not $version) { throw 'Version not found in Directory.Build.props.' }

Remove-Item -LiteralPath $release, $extras, $publishRoot, $installerRoot -Recurse -Force -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Path $release, $extras, $publishRoot -Force | Out-Null

Invoke-Step 'Restore tools' { dotnet tool restore }
# ContinuousIntegrationBuild maps local source paths to /_/ so binaries never embed this machine's folder layout.
$deterministic = '-p:ContinuousIntegrationBuild=true'
Invoke-Step 'Build (Release)' { dotnet build $solution -c Release --nologo $deterministic }

if (-not $SkipTests) {
    Invoke-Step 'Unit and integration tests' {
        if ($UseDotnetHost) {
            $tests = Get-ChildItem (Join-Path $root 'tests\CombPilot.Tests\bin\Release') -Recurse -Filter 'CombPilot.Tests.dll' | Select-Object -First 1
            dotnet exec $tests.FullName -xml (Join-Path $extras 'test-results.xml')
        }
        else {
            dotnet test -c Release --no-build --project (Join-Path $root 'tests\CombPilot.Tests\CombPilot.Tests.csproj')
        }
    }
}

Invoke-Step 'Dependency vulnerability audit' {
    $report = dotnet list $solution package --vulnerable --include-transitive 2>&1
    # Show paths relative to the repository rather than this machine's folders.
    $report | ForEach-Object { "$_".Replace($root, '.') } | Set-Content (Join-Path $extras 'vulnerability-report.txt')
    if ($report -match 'has the following vulnerable packages') {
        $report | Write-Host
        throw 'Vulnerable packages found.'
    }
}

Invoke-Step 'SBOM (CycloneDX)' {
    dotnet dotnet-CycloneDX $appProject --output $extras --filename $sbomName --output-format Json `
        --set-name CombPilot --set-version $version --set-type Application
}

foreach ($rid in $RuntimeIdentifiers) {
    $arch = $rid.Split('-')[1]
    $publish = Join-Path $publishRoot $rid

    Invoke-Step "Publish $rid" {
        dotnet publish $appProject -c Release -r $rid --self-contained true -o $publish --nologo $deterministic
    }

    # Remove debug symbols from the shipped folder; they are archived separately.
    $symbols = Join-Path $extras "CombPilot-$version-$rid-symbols.zip"
    Get-ChildItem $publish -Filter 'CombPilot*.pdb' | Compress-Archive -DestinationPath $symbols -Force
    Get-ChildItem $publish -Filter '*.pdb' | Remove-Item -Force
    Copy-Item (Join-Path $extras $sbomName) $publish

    foreach ($required in 'CombPilot.exe', 'LICENSE', 'NOTICE', 'THIRD-PARTY-NOTICES.md', 'PRIVACY.md', $sbomName) {
        if (-not (Test-Path (Join-Path $publish $required))) { throw "Publish output for $rid is missing $required." }
    }

    Invoke-Sign (Get-ChildItem $publish -Filter 'CombPilot*.*' | Where-Object Extension -in '.exe', '.dll' | ForEach-Object FullName)

    Invoke-Step "Portable ZIP $rid" {
        # Antivirus scanners can briefly lock freshly built executables, so retry, then verify the archive.
        $zipPath = Join-Path $extras "CombPilot-$version-$rid-portable.zip"
        Add-Type -AssemblyName System.IO.Compression.FileSystem
        for ($attempt = 1; ; $attempt++) {
            try {
                Remove-Item -LiteralPath $zipPath -Force -ErrorAction SilentlyContinue
                [System.IO.Compression.ZipFile]::CreateFromDirectory($publish, $zipPath, [System.IO.Compression.CompressionLevel]::Optimal, $false)
                break
            }
            catch [System.IO.IOException], [System.UnauthorizedAccessException] {
                if ($attempt -ge 5) { throw "Could not read the publish output for $rid. If Windows blocks new executables on this device, build this runtime in CI instead (-RuntimeIdentifiers). $($_.Exception.Message)" }
                Write-Warning "ZIP attempt $attempt failed ($($_.Exception.Message)); retrying."
                Start-Sleep -Seconds (5 * $attempt)
            }
        }

        $expected = (Get-ChildItem $publish -Recurse -File).Count
        $archive = [System.IO.Compression.ZipFile]::OpenRead($zipPath)
        try { $actual = @($archive.Entries | Where-Object { $_.Name }).Count } finally { $archive.Dispose() }
        if ($actual -ne $expected) { throw "ZIP for $rid has $actual files; expected $expected." }
    }

    Invoke-Step "Installers $rid (.msi and Setup.exe)" {
        $installerArgs = @('-c', 'Release', '--nologo', "-p:InstallerPlatform=$arch")
        if ($CertificateThumbprint) {
            $installerArgs += "-p:SigningThumbprint=$CertificateThumbprint", "-p:TimestampUrl=$TimestampUrl", "-p:SignToolPath=$(Get-SignTool)"
        }

        dotnet build $msiProject @installerArgs "-p:AppPublishDir=$publish"
        if ($LASTEXITCODE -ne 0) { throw ".msi build for $rid failed with exit code $LASTEXITCODE." }
        dotnet build $setupProject @installerArgs
        if ($LASTEXITCODE -ne 0) { throw "Setup.exe build for $rid failed with exit code $LASTEXITCODE." }

        foreach ($name in "CombPilot-$version-$arch.msi", "CombPilot-$version-$arch-Setup.exe") {
            Copy-Item (Join-Path $installerRoot "$arch\$name") $release
        }
    }

    if ($Msix) {
        Invoke-Step "MSIX $rid" {
            $msixOut = Join-Path $root "artifacts\msix\$rid\"
            dotnet publish $appProject -c Release -r $rid --self-contained true --nologo $deterministic `
                -p:PackagingMode=Msix -p:GenerateAppxPackageOnBuild=true -p:AppxPackageDir=$msixOut `
                -p:AppxPackageSigningEnabled=false -p:AppxSymbolPackageEnabled=false -p:DebugType=none -p:Platform=$arch
            $msixFile = Get-ChildItem $msixOut -Recurse -Filter '*.msix' | Sort-Object LastWriteTime -Descending | Select-Object -First 1
            if (-not $msixFile) { throw "No MSIX produced for $rid." }
            $suffix = if ($CertificateThumbprint) { '' } else { '-unsigned' }
            $target = Join-Path $extras "CombPilot-$version-$rid$suffix.msix"
            Copy-Item $msixFile.FullName $target
            Invoke-Sign @($target)
        }
    }
}

Invoke-Step 'Checksums' {
    # GitHub also shows a SHA-256 digest next to every release download.
    Get-ChildItem $release, $extras -File | Where-Object Name -ne 'SHA256SUMS.txt' | Sort-Object Name | ForEach-Object {
        '{0}  {1}' -f (Get-FileHash $_.FullName -Algorithm SHA256).Hash.ToLowerInvariant(), $_.Name
    } | Set-Content (Join-Path $extras 'SHA256SUMS.txt') -Encoding ascii
}

Write-Host 'Release downloads (artifacts\release):' -ForegroundColor Green
Get-ChildItem $release | Format-Table Name, Length -AutoSize
Write-Host 'Other outputs (artifacts\release-extras):' -ForegroundColor Green
Get-ChildItem $extras | Format-Table Name, Length -AutoSize
