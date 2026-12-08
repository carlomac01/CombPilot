# Third-party notices

CombPilot's own source code is licensed under the [Apache License 2.0](LICENSE). Binary releases
(portable ZIP and MSIX) also contain the third-party components listed below. Each is used under its own
licence; CombPilot's licence does not change those licences.

The complete licence and notice files of the Microsoft components are shipped in the `licenses` folder of
every binary release. The full dependency inventory, including build-time and test-only packages, is in
[DEPENDENCIES.md](DEPENDENCIES.md).

## Components redistributed in binary releases

| Component | Version | Licence | Notice files in release |
|---|---|---|---|
| PdfPig (UglyToad.PdfPig.*) | 0.1.16 | Apache-2.0 | this file (see below) |
| ↳ Adobe CMap resources (92 files, embedded in UglyToad.PdfPig.dll) | — | BSD-3-Clause, © Adobe Systems Incorporated | this file |
| ↳ Adobe Glyph List and ZapfDingbats glyph list (embedded in UglyToad.PdfPig.Fonts.dll) | — | BSD-3-Clause, © Adobe Systems Incorporated | this file |
| ↳ Adobe Core 14 AFM font metrics, with Adobe's `MustRead.html` (embedded in UglyToad.PdfPig.Fonts.dll) | — | Adobe AFM terms (permissive, see below) | this file |
| ↳ sRGB2014.icc colour profile (embedded in UglyToad.PdfPig.dll) | — | ICC profile licence (see below) | this file |
| ↳ "additional" glyph list (from Apache PDFBox) | — | Apache-2.0, The Apache Software Foundation | this file |
| .NET runtime (Microsoft.NETCore.App) | 10.0 (self-contained) | MIT | `licenses/dotnet/LICENSE.txt`, `licenses/dotnet/THIRD-PARTY-NOTICES.txt` |
| Microsoft.Extensions.DependencyInjection (+ Abstractions) | 11.0.0 | MIT | below |
| Microsoft.Extensions.Logging (+ Abstractions, Options, Primitives, System.Diagnostics.DiagnosticSource) | 11.0.0 | MIT | below |
| CommunityToolkit.Mvvm | 8.4.2 | MIT | below |
| Markdig | 1.6.0 | BSD-2-Clause | below |
| Windows App SDK (WinUI, Foundation, InteractiveExperiences, Base) | 2.6.5 | Microsoft Software License Terms – Microsoft Windows App SDK | `licenses/WindowsAppSDK/LICENSE.txt`, `NOTICE-WinUI.txt`, `NOTICE-Base.txt` |
| Microsoft Edge WebView2 loader (WebView2Loader.dll, via WinUI) | 1.0.3719.77 | BSD-style licence (Microsoft Corporation) | `licenses/WebView2/LICENSE.txt`, `licenses/WebView2/NOTICE.txt` |
| Windows SDK .NET projection (Microsoft.Windows.SDK.NET.dll) | 10.0.19041.57 | Microsoft Windows SDK licence terms (<https://aka.ms/WinSDKLicenseURL>) | see link |

### Windows App SDK terms that apply to binary releases

The Windows App SDK files are "distributable code" under section 3 of Microsoft's licence. Anyone who
distributes CombPilot binaries must meet section 3(b): add significant primary functionality (CombPilot does),
require distributors and end users to agree to terms that protect the distributable code and Microsoft at
least as much as Microsoft's licence, and indemnify Microsoft as described in section 3(b)(iii). By
installing or using a CombPilot binary release you agree that the Windows App SDK components it contains are
licensed to you under the Microsoft Software License Terms in `licenses/WindowsAppSDK/LICENSE.txt`, not under
the Apache License.

These obligations fall on the distributor. The project owner has accepted them for official CombPilot binary
releases; anyone else who redistributes CombPilot binaries must accept them too.

## Windows components used but not redistributed

CombPilot uses Windows' built-in **text recognition** (`Windows.Media.Ocr`), **PDF rendering**
(`Windows.Data.Pdf`), **imaging** and **data protection (DPAPI)** APIs. These are part of Windows and are
not included in CombPilot. OCR languages are those installed in Windows.

## PdfPig — Apache License 2.0

PdfPig (NuGet author "UglyToad"; <https://github.com/UglyToad/PdfPig>, the PdfPig contributors) is licensed
under the Apache License, Version 2.0. The full licence text is the same as CombPilot's own [LICENSE](LICENSE).
PdfPig is used without modification.

PdfPig includes a glyph list derived from **Apache PDFBox**:

```
Apache PDFBox
This product includes software developed at The Apache Software Foundation (https://www.apache.org/).
Licensed under the Apache License, Version 2.0.
```

## Adobe CMap resources and glyph lists — BSD 3-Clause

```
Copyright 1990-2009 Adobe Systems Incorporated.
Copyright 1997, 1998, 2002, 2007, 2010 Adobe Systems Incorporated.
All rights reserved.

Redistribution and use in source and binary forms, with or without modification, are permitted provided
that the following conditions are met:

Redistributions of source code must retain the above copyright notice, this list of conditions and the
following disclaimer.

Redistributions in binary form must reproduce the above copyright notice, this list of conditions and the
following disclaimer in the documentation and/or other materials provided with the distribution.

Neither the name of Adobe Systems Incorporated nor the names of its contributors may be used to endorse or
promote products derived from this software without specific prior written permission.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS" AND ANY EXPRESS OR IMPLIED
WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A
PARTICULAR PURPOSE ARE DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE FOR ANY
DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL DAMAGES (INCLUDING, BUT NOT LIMITED TO,
PROCUREMENT OF SUBSTITUTE GOODS OR SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION)
HOWEVER CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY, OR TORT (INCLUDING
NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE OF THIS SOFTWARE, EVEN IF ADVISED OF THE
POSSIBILITY OF SUCH DAMAGE.
```

## Adobe Core 14 AFM font metrics

The 14 AFM files carry "Copyright (c) 1985, 1987, 1989, 1990, 1997 Adobe Systems Incorporated. All Rights
Reserved." They are distributed, unmodified and together with Adobe's `MustRead.html`, inside
`UglyToad.PdfPig.Fonts.dll`, under these terms:

```
This file and the 14 PostScript(R) AFM files it accompanies may be used, copied, and distributed for any
purpose and without charge, with or without modification, provided that all copyright notices are retained;
that the AFM files are not distributed without this file; that all modifications to this file or any of the
AFM files are prominently noted in the modified file(s); and that this paragraph is not modified. Adobe
Systems has no responsibility or obligation to support the use of the AFM files.
```

## sRGB2014 ICC profile

"sRGB2014 — IEC 61966-2-1 Default RGB Colour Space - sRGB. Copyright International Color Consortium, 2015."
Licence (<https://www.color.org/profiles2.xalter>): "This profile is made available by the International
Color Consortium, and may be copied, distributed, embedded, made, used, and sold without restriction."

## MIT licence (applies to the MIT components above)

Copyright (c) .NET Foundation and Contributors (.NET runtime, Microsoft.Extensions.*, System.Diagnostics.DiagnosticSource, CommunityToolkit.Mvvm)

```
The MIT License (MIT)

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

## Markdig — BSD 2-Clause

Markdig renders the licence, notices, dependency list and privacy statement inside the app.

```
Copyright (c) 2016-2026, Alexandre Mutel
All rights reserved.

Redistribution and use in source and binary forms, with or without modification
, are permitted provided that the following conditions are met:

1. Redistributions of source code must retain the above copyright notice, this
   list of conditions and the following disclaimer.

2. Redistributions in binary form must reproduce the above copyright notice,
   this list of conditions and the following disclaimer in the documentation
   and/or other materials provided with the distribution.

THIS SOFTWARE IS PROVIDED BY THE COPYRIGHT HOLDERS AND CONTRIBUTORS "AS IS" AND
ANY EXPRESS OR IMPLIED WARRANTIES, INCLUDING, BUT NOT LIMITED TO, THE IMPLIED
WARRANTIES OF MERCHANTABILITY AND FITNESS FOR A PARTICULAR PURPOSE ARE
DISCLAIMED. IN NO EVENT SHALL THE COPYRIGHT HOLDER OR CONTRIBUTORS BE LIABLE
FOR ANY DIRECT, INDIRECT, INCIDENTAL, SPECIAL, EXEMPLARY, OR CONSEQUENTIAL
DAMAGES (INCLUDING, BUT NOT LIMITED TO, PROCUREMENT OF SUBSTITUTE GOODS OR
SERVICES; LOSS OF USE, DATA, OR PROFITS; OR BUSINESS INTERRUPTION) HOWEVER
CAUSED AND ON ANY THEORY OF LIABILITY, WHETHER IN CONTRACT, STRICT LIABILITY,
OR TORT (INCLUDING NEGLIGENCE OR OTHERWISE) ARISING IN ANY WAY OUT OF THE USE
OF THIS SOFTWARE, EVEN IF ADVISED OF THE POSSIBILITY OF SUCH DAMAGE.
```
## Fonts and icons

CombPilot uses the Segoe UI Variable and Segoe Fluent Icons fonts that are part of Windows; they are not
included in CombPilot. The application icon and tile artwork are original works generated by
`tools/AssetGenerator` and are covered by CombPilot's licence.
