# Copyright (c) 2026 Carlo Cunanan.
# SPDX-License-Identifier: Apache-2.0
<#
.SYNOPSIS
    Captures the README screenshots from the real app, using a generated folder of neutral demo documents.

.DESCRIPTION
    Creates demo documents (PDF, Word, Excel, PowerPoint, text and a scanned image), starts the DevHost build of
    CombPilot with an isolated data folder, indexes and searches the demo folder, and saves window screenshots to
    docs/images. The demo folder lives in the Public Documents folder by default so no user name appears in the
    screenshots. Everything the script creates, except the screenshots, is deleted afterwards.

    Needs an interactive desktop, Microsoft Edge (to print the demo PDF) and the DevHost build:
    ./build/Start-DevHost.ps1 -NoStart

.EXAMPLE
    ./build/Capture-Screenshots.ps1
#>
[CmdletBinding()]
param(
    [string]$DemoRoot = (Join-Path ([Environment]::GetFolderPath('CommonDocuments')) 'CombPilot demo'),
    [string]$OutputDirectory = (Join-Path (Split-Path -Parent $PSScriptRoot) 'docs\images'),
    # Window size in physical pixels.
    [int]$Width = 1600,
    [int]$Height = 1000
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.IO.Compression
Add-Type -TypeDefinition @'
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
public static class CaptureNative
{
    [DllImport("user32.dll")] static extern bool SetProcessDpiAwarenessContext(IntPtr value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr hWnd, int attribute, out RECT value, int size);
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left, Top, Right, Bottom; }

    public static void MakeDpiAware() { SetProcessDpiAwarenessContext(new IntPtr(-4)); }

    public static void Resize(IntPtr hWnd, int width, int height) { SetWindowPos(hWnd, IntPtr.Zero, 20, 20, width, height, 0x0004 | 0x0010); }

    // Copies the window from the screen, without its invisible resize border (DWM extended frame bounds).
    // PrintWindow is not used: it renders WinUI content at 100% scale whatever the display scaling is.
    public static void Capture(IntPtr hWnd, string path)
    {
        SetWindowPos(hWnd, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010); // topmost, so nothing covers it
        SetForegroundWindow(hWnd); // an active window draws its title bar in full colour
        System.Threading.Thread.Sleep(600);
        RECT frame;
        DwmGetWindowAttribute(hWnd, 9, out frame, Marshal.SizeOf(typeof(RECT)));
        SetCursorPos(frame.Right + 40, frame.Bottom - 40); // park the pointer beside the window so no tooltip shows
        System.Threading.Thread.Sleep(800);
        var bounds = new Rectangle(frame.Left, frame.Top, frame.Right - frame.Left, frame.Bottom - frame.Top);
        using (var image = new Bitmap(bounds.Width, bounds.Height))
        {
            using (var g = Graphics.FromImage(image)) { g.CopyFromScreen(bounds.Location, Point.Empty, bounds.Size); }
            image.Save(path, ImageFormat.Png);
        }
        SetWindowPos(hWnd, new IntPtr(-2), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
    }
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr hWnd);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] static extern void mouse_event(uint flags, int dx, int dy, uint data, UIntPtr extra);

    public static void Click(IntPtr hWnd, int x, int y)
    {
        SetForegroundWindow(hWnd);
        SetCursorPos(x, y);
        System.Threading.Thread.Sleep(150);
        mouse_event(0x0002, 0, 0, 0, UIntPtr.Zero); // left down
        mouse_event(0x0004, 0, 0, 0, UIntPtr.Zero); // left up
    }
}
'@ -ReferencedAssemblies System.Drawing
[CaptureNative]::MakeDpiAware()

$A = [System.Windows.Automation.AutomationElement]

function Find-ById($window, [string]$id, [int]$timeoutSeconds = 15) {
    $condition = New-Object System.Windows.Automation.PropertyCondition($A::AutomationIdProperty, $id)
    $deadline = (Get-Date).AddSeconds($timeoutSeconds)
    do {
        $element = $window.FindFirst('Descendants', $condition)
        if ($element) { return $element }
        Start-Sleep -Milliseconds 200
    } while ((Get-Date) -lt $deadline)
    throw "Element '$id' not found."
}

function Invoke-Element($window, [string]$id) {
    (Find-ById $window $id).GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
}

function Set-Navigation($window, [string]$name) {
    $condition = New-Object System.Windows.Automation.AndCondition(
        (New-Object System.Windows.Automation.PropertyCondition($A::NameProperty, $name)),
        (New-Object System.Windows.Automation.PropertyCondition($A::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem)))
    # A real click, not UI Automation selection: selecting through UI Automation gives the item keyboard focus, which
    # keeps its tooltip open in the screenshot.
    $item = $window.FindFirst('Descendants', $condition)
    $r = $item.Current.BoundingRectangle
    [CaptureNative]::Click([IntPtr]$window.Current.NativeWindowHandle, [int]($r.X + $r.Width / 2), [int]($r.Y + $r.Height / 2))
    Start-Sleep -Milliseconds 900
}

function Select-Result($window, [int]$index) {
    $condition = New-Object System.Windows.Automation.PropertyCondition($A::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem)
    $items = (Find-ById $window 'ResultsList').FindAll('Children', $condition)
    $items[$index].GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Start-Sleep -Milliseconds 700
}

function Search-Text($window, [string]$text) {
    # The search box is a composite control: type into the text box inside it.
    $box = Find-ById $window 'QueryBox'
    $edit = $box.FindFirst('Descendants', (New-Object System.Windows.Automation.PropertyCondition($A::ControlTypeProperty, [System.Windows.Automation.ControlType]::Edit)))
    if ($edit) { $box = $edit }
    $box.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($text)
    Start-Sleep -Milliseconds 200
    Invoke-Element $window 'SearchButton'
    Start-Sleep -Milliseconds 1200
    # Keyboard focus in the search box shows its Ctrl+F tooltip; move it to the results.
    $first = (Find-ById $window 'ResultsList').FindFirst('Children', (New-Object System.Windows.Automation.PropertyCondition($A::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem)))
    if ($first) { try { $first.SetFocus() } catch { Write-Verbose 'Could not move focus to the results.' } }
    Start-Sleep -Milliseconds 300
}

function Save-Window($session, [string]$name) {
    Start-Sleep -Milliseconds 900
    $path = Join-Path $OutputDirectory "$name.png"
    [CaptureNative]::Capture([IntPtr]$session.Window.Current.NativeWindowHandle, $path)
    Write-Host "  saved $path"
}

function New-ZipDocument([string]$path, [hashtable]$parts) {
    $stream = [System.IO.File]::Create($path)
    try {
        $zip = New-Object System.IO.Compression.ZipArchive($stream, [System.IO.Compression.ZipArchiveMode]::Create)
        foreach ($name in $parts.Keys) {
            $writer = New-Object System.IO.StreamWriter($zip.CreateEntry($name).Open(), (New-Object System.Text.UTF8Encoding($false)))
            $writer.Write($parts[$name]); $writer.Dispose()
        }
        $zip.Dispose()
    }
    finally { $stream.Dispose() }
}

function New-DemoDocuments([string]$folder) {
    New-Item -ItemType Directory -Force -Path $folder, (Join-Path $folder 'Archive') | Out-Null
    $w = 'xmlns:w="http://schemas.openxmlformats.org/wordprocessingml/2006/main"'
    $wordParagraphs = { param($lines) ($lines | ForEach-Object { "<w:p><w:r><w:t xml:space=`"preserve`">$_</w:t></w:r></w:p>" }) -join '' }

    New-ZipDocument (Join-Path $folder 'Phase 2 kickoff agenda.docx') @{
        'word/document.xml' = "<?xml version=`"1.0`"?><w:document $w><w:body>" + (& $wordParagraphs @(
            'Kickoff agenda',
            'The Phase 2 Review will be held on Thursday at 10:00 in the main meeting room.',
            'Please bring the updated budget, the risk register and the supplier shortlist.')) + '</w:body></w:document>'
    }
    New-ZipDocument (Join-Path $folder 'Archive\Phase 1 retrospective.docx') @{
        'word/document.xml' = "<?xml version=`"1.0`"?><w:document $w><w:body>" + (& $wordParagraphs @(
            'Phase 1 retrospective',
            'What went well: early user testing and weekly demos. What to improve: estimates for integration work.')) + '</w:body></w:document>'
    }
    New-ZipDocument (Join-Path $folder 'Budget 2026.xlsx') @{
        'xl/sharedStrings.xml' = '<?xml version="1.0"?><sst xmlns="http://schemas.openxmlformats.org/spreadsheetml/2006/main">' +
            (@('Line item', 'Amount', 'Venue hire for the Phase 2 Review', '1,250', 'Licences', '4,800', 'Contractors', '18,400') |
                ForEach-Object { "<si><t>$_</t></si>" }) -join '' + '</sst>'
    }
    New-ZipDocument (Join-Path $folder 'Roadmap.pptx') @{
        'ppt/slides/slide1.xml' = '<?xml version="1.0"?><p:sld xmlns:p="http://schemas.openxmlformats.org/presentationml/2006/main" xmlns:a="http://schemas.openxmlformats.org/drawingml/2006/main"><p:cSld><p:spTree><p:sp><p:txBody>' +
            '<a:p><a:r><a:t>Roadmap 2026</a:t></a:r></a:p><a:p><a:r><a:t>March: Phase 2 Review and go/no-go decision</a:t></a:r></a:p><a:p><a:r><a:t>June: pilot with two teams</a:t></a:r></a:p>' +
            '</p:txBody></p:sp></p:spTree></p:cSld></p:sld>'
    }
    Set-Content -Encoding UTF8 -Path (Join-Path $folder 'Meeting notes.txt') -Value @(
        'Weekly meeting notes',
        '- Supplier shortlist agreed.',
        '- Action: circulate the slides before the Phase 2 review.',
        '- Next meeting: Monday.')
    Set-Content -Encoding UTF8 -Path (Join-Path $folder 'Supplier quotes.csv') -Value @('Supplier,Quote,Valid until', 'Northwind,12400,30 June', 'Contoso,11950,15 July')

    # A text PDF printed by Edge; the phrase is split across a line break on purpose.
    $html = Join-Path $env:TEMP 'combpilot-demo-status.html'
    Set-Content -Encoding UTF8 -Path $html -Value @'
<!doctype html><html><body style="font:16px/1.5 Segoe UI,Arial;margin:60px;width:520px">
<h1 style="font-weight:600">Status report - March</h1>
<p>Delivery is on track. The design work for the next stage is complete and the team is preparing for the Phase 2
<br>Review with the steering group.</p>
<p>Risks: one supplier has not yet confirmed dates. Mitigation: a second quote has been requested.</p>
</body></html>
'@
    $edge = @("${env:ProgramFiles(x86)}\Microsoft\Edge\Application\msedge.exe", "$env:ProgramFiles\Microsoft\Edge\Application\msedge.exe") | Where-Object { Test-Path $_ } | Select-Object -First 1
    if (-not $edge) { throw 'Microsoft Edge is needed to create the demo PDF.' }
    $pdf = Join-Path $folder 'Status report March.pdf'
    & $edge --headless=new --disable-gpu --no-pdf-header-footer "--print-to-pdf=$pdf" ([Uri]$html).AbsoluteUri 2>$null | Out-Null
    $deadline = (Get-Date).AddSeconds(30)
    while (-not (Test-Path $pdf) -and (Get-Date) -lt $deadline) { Start-Sleep -Milliseconds 300 }
    Remove-Item $html -ErrorAction SilentlyContinue

    # A "scanned" memo: text rendered into a picture, so it can only be read with OCR.
    $bitmap = New-Object System.Drawing.Bitmap(1400, 700)
    $g = [System.Drawing.Graphics]::FromImage($bitmap)
    $g.Clear([System.Drawing.Color]::FromArgb(250, 248, 242))
    $g.TextRenderingHint = 'AntiAliasGridFit'
    $title = New-Object System.Drawing.Font('Segoe UI', 44, [System.Drawing.FontStyle]::Bold)
    $body = New-Object System.Drawing.Font('Segoe UI', 30)
    $ink = [System.Drawing.Brushes]::Black
    $g.DrawString('MEMO', $title, $ink, 80, 70)
    $g.DrawString('To: Project team', $body, $ink, 80, 200)
    $g.DrawString('The Phase 2 Review has moved to Friday.', $body, $ink, 80, 300)
    $g.DrawString('Please update your calendars.', $body, $ink, 80, 380)
    $g.Dispose()
    $bitmap.Save((Join-Path $folder 'Scanned memo.png'), [System.Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
}

function Start-App([string]$dataDirectory, [string]$theme) {
    $dll = Get-ChildItem (Join-Path $root 'artifacts\devhost\CombPilot.App\bin') -Recurse -Filter 'CombPilot.dll' -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $dll) { throw 'Build the DevHost flavour first: ./build/Start-DevHost.ps1 -NoStart' }
    New-Item -ItemType Directory -Force -Path $dataDirectory | Out-Null
    @{ Folder = $documents; Theme = $theme; UseOcr = $true; UpdateIndexOnStart = $false; IncludeSubfolders = $true } |
        ConvertTo-Json | Set-Content -Encoding UTF8 (Join-Path $dataDirectory 'settings.json')

    $info = New-Object System.Diagnostics.ProcessStartInfo('dotnet')
    $info.UseShellExecute = $false
    $info.WorkingDirectory = $dll.DirectoryName
    $info.Arguments = "exec `"$($dll.FullName)`""
    $info.EnvironmentVariables['COMBPILOT_DATA_DIR'] = $dataDirectory
    $info.EnvironmentVariables['MICROSOFT_WINDOWSAPPRUNTIME_BASE_DIRECTORY'] = $dll.DirectoryName + '\'
    $process = [System.Diagnostics.Process]::Start($info)

    $condition = New-Object System.Windows.Automation.AndCondition(
        (New-Object System.Windows.Automation.PropertyCondition($A::ProcessIdProperty, $process.Id)),
        (New-Object System.Windows.Automation.PropertyCondition($A::ControlTypeProperty, [System.Windows.Automation.ControlType]::Window)))
    $deadline = (Get-Date).AddSeconds(45)
    do {
        Start-Sleep -Milliseconds 250
        $window = $A::RootElement.FindFirst('Children', $condition)
    } while (-not ($window -and $window.Current.Name -eq 'CombPilot') -and (Get-Date) -lt $deadline)
    if (-not $window) { $process.Kill(); throw 'The main window did not appear.' }

    [CaptureNative]::Resize([IntPtr]$window.Current.NativeWindowHandle, $Width, $Height)
    Start-Sleep -Seconds 1
    [pscustomobject]@{ Process = $process; Window = $window }
}

function Stop-App($session) {
    try { $session.Window.GetCurrentPattern([System.Windows.Automation.WindowPattern]::Pattern).Close() } catch { }
    if (-not $session.Process.WaitForExit(10000)) { $session.Process.Kill() }
}

$documents = Join-Path $DemoRoot 'Project documents'
$data = Join-Path $DemoRoot 'App data' # shown on the Settings page, so not under the user profile
if (Test-Path $DemoRoot) { throw "$DemoRoot already exists; remove it or pass -DemoRoot." }
New-Item -ItemType Directory -Force -Path $OutputDirectory | Out-Null

try {
    Write-Host '==> Creating demo documents'
    New-DemoDocuments $documents
    # The README shows the scanned memo beside the text CombPilot found in it.
    Copy-Item -LiteralPath (Join-Path $documents 'Scanned memo.png') -Destination (Join-Path $OutputDirectory 'demo-scanned-memo.png') -Force

    foreach ($theme in 'Light', 'Dark') {
        Write-Host "==> $theme theme"
        $session = Start-App (Join-Path $data $theme) $theme
        try {
            $suffix = $theme.ToLowerInvariant()
            Invoke-Element $session.Window 'IndexFolderButton'
            Find-ById $session.Window 'UpdateIndexButton' 90 | Out-Null
            Search-Text $session.Window 'Phase 2 Review'
            Save-Window $session "search-$suffix"

            if ($theme -eq 'Light') {
                $names = (Find-ById $session.Window 'ResultsList').FindAll('Children', (New-Object System.Windows.Automation.PropertyCondition($A::ControlTypeProperty, [System.Windows.Automation.ControlType]::ListItem))) | ForEach-Object { $_.Current.Name }
                $ocr = [Array]::FindIndex([string[]]$names, [Predicate[string]] { param($n) $n -like 'Scanned memo*' })
                if ($ocr -ge 0) { Select-Result $session.Window $ocr; Save-Window $session 'ocr-light' }
                Set-Navigation $session.Window 'Settings'; Save-Window $session 'settings-light'
                Set-Navigation $session.Window 'About'; Save-Window $session 'about-light'
            }
            else {
                [CaptureNative]::Resize([IntPtr]$session.Window.Current.NativeWindowHandle, 760, $Height)
                Start-Sleep -Seconds 1
                Save-Window $session 'narrow-dark'
            }
        }
        finally { Stop-App $session }
    }
}
finally {
    Remove-Item -LiteralPath $DemoRoot, $data -Recurse -Force -ErrorAction SilentlyContinue
}
