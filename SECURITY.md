# Security policy

## Supported versions

| Version | Supported |
|---|---|
| 1.0.x | Yes |

## Reporting a vulnerability

Please **do not** report security vulnerabilities in public issues.

Report privately through GitHub's **private vulnerability reporting** (the repository's *Security* tab, then
*Report a vulnerability*). The maintainers must enable this when the repository is published. Please include:

- the CombPilot version and Windows version
- steps to reproduce, or a proof of concept (please do not send real personal documents)
- the impact you observed or expect

We aim to acknowledge reports within 5 business days and to agree a disclosure timeline with you.

## Security design summary

The full threat model is in [docs/THREAT-MODEL.md](docs/THREAT-MODEL.md). Key controls:

- **Documents are untrusted input.** Files are size-limited (256 MB), each read has a time limit, and extracted
  text is capped per document. Office files are read with DTDs and external entities **prohibited** (no XXE),
  and every ZIP part is size-limited while it is decompressed (no decompression bombs). PDF parsing uses the
  managed PdfPig library; scanned pages and images are decoded by Windows components.
- **Encrypted index.** Extracted text is stored only in an index encrypted with Windows Data Protection
  (DPAPI) for the current user. DPAPI also detects tampering. Index entries loaded from disk are validated so
  their paths cannot point outside the indexed folder.
- **No code execution from search results.** **Open** passes only the document types CombPilot indexes to the
  Windows shell; executables and scripts are never started. Explorer is started without a shell and with a
  quoted path.
- **Search input is never a pattern.** Search text is escaped before it becomes a regular expression, and
  matching has a time-out (no ReDoS).
- **CSV export is formula-safe.** Cells beginning with `=`, `+`, `-`, `@` or control characters are prefixed
  so document text cannot run as a spreadsheet formula.
- **Least privilege, no network.** CombPilot runs as the invoking user (`asInvoker`), never asks for elevation,
  stores no credentials and makes no network connections.
- **Private logs.** Logs contain counts and error types only, never document text or search terms.
