# Third-party notices

CombPilot's own source code is licensed under the [Apache License 2.0](LICENSE). Binary releases (the
`.msi` and `Setup.exe` installers, and the portable ZIP) also contain the third-party components listed below.
Each is used under its own licence; CombPilot's licence does not change those licences.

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
| WiX Toolset installer parts: the Burn engine and standard Setup window in `Setup.exe`, the standard dialogs in the `.msi` | 7.0.1 | MS-RL, © .NET Foundation and contributors | this file (see below) |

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

## WiX Toolset — Microsoft Reciprocal License (MS-RL)

The installers are built with the WiX Toolset 7.0.1. `Setup.exe` contains its unmodified Burn engine and
standard bootstrapper application; the `.msi` contains its unmodified standard dialogs. Their source code is
available at <https://github.com/wixtoolset/wix/tree/v7.0.1>. CombPilot does not modify any WiX file.

```
Copyright (c) .NET Foundation and contributors.
This software is released under the Microsoft Reciprocal License (MS-RL) (the "License"); you may not use the software except in compliance with the License.

The text of the Microsoft Reciprocal License (MS-RL) can be found online at:
 http://opensource.org/licenses/ms-rl


Microsoft Reciprocal License (MS-RL)

This license governs use of the accompanying software. If you use the software, you accept this license. If you do not accept the license, do not use the software.

1. Definitions
 The terms "reproduce," "reproduction," "derivative works," and "distribution" have the same meaning here as under U.S. copyright law.
 A "contribution" is the original software, or any additions or changes to the software.
 A "contributor" is any person that distributes its contribution under this license.
 "Licensed patents" are a contributor's patent claims that read directly on its contribution.

2. Grant of Rights
 (A) Copyright Grant- Subject to the terms of this license, including the license conditions and limitations in section 3, each contributor grants you a non-exclusive, worldwide, royalty-free copyright license to reproduce its contribution, prepare derivative works of its contribution, and distribute its contribution or any derivative works that you create.
 (B) Patent Grant- Subject to the terms of this license, including the license conditions and limitations in section 3, each contributor grants you a non-exclusive, worldwide, royalty-free license under its licensed patents to make, have made, use, sell, offer for sale, import, and/or otherwise dispose of its contribution in the software or derivative works of the contribution in the software.

3. Conditions and Limitations
 (A) Reciprocal Grants- For any file you distribute that contains code from the software (in source code or binary format), you must provide recipients the source code to that file along with a copy of this license, which license will govern that file. You may license other files that are entirely your own work and do not contain code from the software under any terms you choose.
 (B) No Trademark License- This license does not grant you rights to use any contributors' name, logo, or trademarks.
 (C) If you bring a patent claim against any contributor over patents that you claim are infringed by the software, your patent license from such contributor to the software ends automatically.
 (D) If you distribute any portion of the software, you must retain all copyright, patent, trademark, and attribution notices that are present in the software.
 (E) If you distribute any portion of the software in source code form, you may do so only under this license by including a complete copy of this license with your distribution. If you distribute any portion of the software in compiled or object code form, you may only do so under a license that complies with this license.
 (F) The software is licensed "as-is." You bear the risk of using it. The contributors give no express warranties, guarantees or conditions. You may have additional consumer rights under your local laws which this license cannot change. To the extent permitted under your local laws, the contributors exclude the implied warranties of merchantability, fitness for a particular purpose and non-infringement.
```

## Fonts and icons

CombPilot uses the Segoe UI Variable and Segoe Fluent Icons fonts that are part of Windows; they are not
included in CombPilot. The application icon, tile artwork and installer artwork are original works generated
by `tools/AssetGenerator` and are covered by CombPilot's licence.
