# Threat model

Method: STRIDE over the data flows below, following Microsoft SDL. Reviewed 2026-11-06 for CombPilot 1.0.0.

## System and trust boundaries

```
[Documents folder] --(file read; OneDrive may download)--> [Extraction: PdfPig / XML / Windows OCR]
        untrusted content                                      │
                                                               ▼
[User] --(query)--> [Search engine] <--(decrypt)-- [Index: %LOCALAPPDATA%\CombPilot\Index, DPAPI]
   │                     │
   │                     └──> [Results UI] --(Open / Show in folder)--> [Windows shell / Explorer]
   └──(Export)--> [CSV file chosen by user]
```

Assets: the content of the documents (often personal information about the people they mention), the integrity
of the user's session (no code execution), and the availability of the app.

Trust assumptions: the signed-in Windows user and administrators are trusted. Document **content** is untrusted:
anyone who can put a file in the folder, such as a parent who e-mailed a letter or an attachment, controls it.

## Threats and mitigations

| # | STRIDE | Threat | Mitigation | Residual risk |
|---|---|---|---|---|
| T1 | Tampering / EoP | A malicious Office file uses XML external entities (XXE) to read local files or reach the network | `DtdProcessing.Prohibit`, `XmlResolver = null`, entity expansion limited; test `Docx_WithDoctype_IsRejectedAsDamaged` | Low |
| T2 | DoS | A decompression bomb or a huge document exhausts memory or disk | 256 MB file limit; each ZIP part limited to 64 MB while decompressing; entry count limit; 4 M characters of text per document; 3-minute time limit per document; at most 50 OCR pages | Low. A pathological PDF may keep one worker busy until the time limit, because PdfPig cannot be interrupted mid-page. |
| T3 | EoP | A parser bug in PdfPig or the Windows image/PDF decoders is exploited | PdfPig is managed (memory-safe) code; Windows decoders are OS components serviced by Windows Update; CombPilot runs `asInvoker` with no elevation | Medium-low: inherent to parsing untrusted files. Keep PdfPig and Windows updated (Dependabot, NuGet audit). |
| T4 | EoP | A search result, or a tampered index entry, makes **Open** run an executable or script | `ShellService.OpenDocument` only opens extensions CombPilot indexes (documents and images, never .exe, .js, .lnk and so on); index paths are validated so they cannot leave the folder (`IsSafeEntry`); Explorer is started without a shell, with the path quoted | Low. Opening a document still uses its associated app, as double-clicking it would (for example macros under Office's own policy). |
| T5 | Information disclosure | Another local user, malware without the user's rights, or a lost backup reads extracted text from the index | Index is encrypted with DPAPI (user scope) and stored under `%LOCALAPPDATA%`; the file name is a hash, not the folder name | Malware running **as the user** can decrypt it, as it can read the original documents. |
| T6 | Tampering | The index file is modified to inject content or paths | DPAPI authenticated encryption fails on tampering, and the index is then rebuilt; entries are re-validated after loading | Low |
| T7 | Information disclosure | Logs leak document text or searches | Logs contain counts, durations and error types only (by design and review); 14-day retention | Low |
| T8 | DoS | A crafted search causes catastrophic regex backtracking | User text is always `Regex.Escape`d; patterns are linear (`\s+` between literals); 2-second match time-out | Low |
| T9 | Tampering | Document text exported to CSV runs as a formula in Excel (CSV injection) | Cells starting with `= + - @` or control characters are prefixed with `'`; every cell is quoted; tests | Low |
| T10 | Information disclosure | Exported CSV files spread personal information | User chooses the location; warning in the user guide and privacy statement | Accepted: the user is responsible for the exported files they save and share |
| T11 | Spoofing / EoP | Path traversal or junctions lead indexing outside the chosen folder | Symbolic links and junctions are not followed; relative paths are validated | Low |
| T12 | Repudiation | — | Not applicable: single-user local tool with no shared state | — |
| T13 | Tampering / Spoofing | Content in the shipped documents (or a modified copy in the install folder) used to open unexpected links or run script in the document viewer | Native rendering (no browser engine, no script); Markdown HTML disabled; only shipped documents and `https` links are clickable; 2 MB size cap | Low |

## Out of scope

Administrator-level attackers; physical attacks on an unlocked session; the security of OneDrive and SharePoint
themselves.
