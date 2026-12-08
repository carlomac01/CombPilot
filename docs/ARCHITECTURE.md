# Architecture

CombPilot is a WinUI 3 desktop app on .NET 10 using MVVM, dependency injection and a layered structure.

```
CombPilot.App (WinUI 3)            views, window, Windows services (pickers, shell, clipboard, theme)
   │
   ▼
CombPilot.Presentation             view models (CommunityToolkit.Mvvm), UI service interfaces – no WinUI types
   │
   ▼
CombPilot.Core                     documents → text → index → search; no UI
   ├─ Documents     DocumentTypes: supported extensions and kinds
   ├─ Extraction    ExtractionService → PdfTextExtractor (PdfPig), OpenXmlTextExtractor, PlainTextExtractor,
   │                LegacyWordExtractor; bounded readers; CloudFiles (OneDrive errors)
   ├─ Ocr           WindowsOcrService (Windows.Media.Ocr + Windows.Data.Pdf)
   ├─ Indexing      FolderScanner → Indexer → IndexStore (Brotli + DPAPI)
   ├─ Search        QueryParser → SearchEngine → SnippetBuilder; CsvExporter
   ├─ Settings      SettingsStore (JSON)
   └─ Diagnostics   FileLoggerProvider, source-generated log messages
```

## Indexing flow

1. **Scan.** `FolderScanner` lists supported files with `FileSystemEnumerable`, without opening them, so
   cloud-only OneDrive files are not downloaded yet. Hidden, system and Office lock (`~$`) files are skipped.
   Symbolic links and junctions are not followed. OneDrive's own cloud folders, which are reparse points without
   a link target, are followed.
2. **Reuse.** `Indexer` loads the previous index and reuses entries whose size and modified time are
   unchanged. Failed entries are always retried. Image and PDF entries read while OCR was off are re-read when
   OCR is turned on. Changing `DocumentIndex.CurrentExtractorVersion` forces a full re-read.
3. **Read.** New and changed files are read in parallel (half the processor count, 1–4 workers).
   `ExtractionService` reads the whole file once, which triggers the OneDrive download in one step. It then
   dispatches by type:
   - **PDF:** PdfPig's `ContentOrderTextExtractor`. If a document has fewer than 25 letters or digits per page,
     it is treated as scanned. Up to 50 pages are rendered with `Windows.Data.Pdf` at about 250 dpi and
     recognised with Windows OCR.
   - **Word, Excel, PowerPoint:** the XML parts are read directly from the ZIP (`<t>` elements, with paragraph
     and break handling). A Word document without text has its embedded pictures recognised with OCR.
   - **Text, RTF, e-mail, HTML, XML:** decoded (BOM, then strict UTF-8, then Latin-1). Markup and RTF control
     words are stripped, and quoted-printable is decoded.
   - **Images:** Windows OCR (scaled down to the engine's maximum dimension when needed).
   - **Word 97-2003:** best-effort recovery of UTF-16 and 8-bit text runs (marked *Approximate*).
4. **Save.** The index (`DocumentIndex` with `IndexEntry` items) is serialised with source-generated
   System.Text.Json, Brotli-compressed, encrypted with DPAPI and written atomically. A cancelled update still
   saves what it has read.

Failures become an `ExtractionResult` with an `ExtractionError` (cloud provider not running, password
protected, damaged, too large, timed out and so on). The UI explains each one in **Files without searchable
text**.

## Search

`QueryParser` turns the query into terms (the whole phrase, or words and "quoted phrases"). Each term becomes an
escaped regular expression in which any whitespace matches any whitespace (`\s+`), typographic quotes and dashes
match their plain forms, and optional whole-word boundaries are added. Expressions are compiled, culture
invariant, and have a 2-second match time-out. `SearchEngine` scans documents in parallel and counts matches
(capped at 1,000 per document). `SnippetBuilder` creates extracts of about 90 characters of context, merges
nearby matches and maps highlight positions through whitespace collapsing. For a few thousand documents this
linear scan takes milliseconds, so no inverted index is needed.

## UI

- `MainWindow`: custom title bar on Mica, `NavigationView` (Search, About, Settings), DPI-aware sizing, and a
  confirmation before closing during indexing.
- `SearchPage`: a folder and index card (first-run prompt, index prompt, progress with Stop), a search box and
  options, an InfoBar, and results as a list plus a details pane. An `AdaptiveTrigger` stacks the panes below
  1,040 px. `SnippetText` is an attached property that renders highlights with semibold runs and a
  `TextHighlighter`, using system highlight colours in high contrast.
- View models expose nullable state through non-null properties (`IStatusSource`), because generated x:Bind
  code skips function bindings whose argument is null.

## Composition and lifetime

`App.OnLaunched` builds a `ServiceProvider` (`ValidateOnBuild`), and every service is a singleton. The DevHost
flavour (`-p:DevHostBuild=true`) is framework-dependent and started through `dotnet.exe`. It exists for Windows
setups that block new, unsigned executables. `App` loads resources from `CombPilot.pri` next to the
assembly so this works.

## Data locations

`%LOCALAPPDATA%\CombPilot` holds `settings.json`, `Index\*.cpidx` (encrypted) and `Logs\CombPilot-yyyyMMdd.log`
(14-day retention). `COMBPILOT_DATA_DIR` relocates it, which the UI tests use.
