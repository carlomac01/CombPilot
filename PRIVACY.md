# Privacy statement

CombPilot is a desktop app that searches inside documents on your own computer. This statement explains
what it does with information. In short: everything stays on your computer, and nothing is sent to the
developer or anyone else.

This is not legal advice. If you use CombPilot for work, or on documents about other people, you remain
responsible for handling the personal information in them under the privacy laws that apply to you (in
Australia, for example, the Privacy Act 1988).

## What CombPilot reads

CombPilot reads the documents in the folder **you choose**, to extract their text. Documents can contain
personal information (for example letters or forms that name people). CombPilot does not change, move,
upload or delete your documents.

If the folder is synchronised with OneDrive and a file is stored only in the cloud, reading it makes
**OneDrive** download it to your computer, as opening it in File Explorer would. That download is performed
by OneDrive under the OneDrive terms that apply to your account; CombPilot itself never connects to the
internet.

## What CombPilot stores, and where

| Data | Location | Protection | Retention and deletion |
|---|---|---|---|
| Extracted document text and file metadata (name, size, date) — the *search index* | `%LOCALAPPDATA%\CombPilot\Index\*.cpidx` | Compressed and encrypted with Windows Data Protection (DPAPI) for your Windows account. The file name is a hash, so the folder name is not visible. | Until you delete it: **Settings > Delete indexes**, or uninstall with `-RemoveUserData`. A file deleted from your folder is removed from the index at the next update. |
| Settings (theme, the chosen folder path, options) | `%LOCALAPPDATA%\CombPilot\settings.json` | Your user profile's permissions | Until uninstalled with `-RemoveUserData` |
| Diagnostic logs (start-up, counts, timings, error types) | `%LOCALAPPDATA%\CombPilot\Logs` | Your user profile's permissions | Deleted automatically after 14 days |
| CSV exports | Wherever **you** save them | Not encrypted by CombPilot | You manage these files |

Logs **never** contain document text or search terms. Searches are not saved.

## What CombPilot does not do

- No account, no sign-in, no telemetry, no analytics, no advertising.
- No network connections. Text recognition (OCR) uses the engine built into Windows and runs on the device.
- No data is shared with the developer of CombPilot or anyone else.

## Exported results

**Export** writes the file names, paths and the first matching extract of each result to a CSV file. That
extract can contain personal information. Store and share exported files carefully, in line with any
policies that apply to you, and delete them when no longer needed.

## Questions

Open an issue in the project repository (do not include personal information in public issues). Report
security problems privately as described in [SECURITY.md](SECURITY.md).
