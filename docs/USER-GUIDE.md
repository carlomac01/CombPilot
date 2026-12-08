# CombPilot user guide

CombPilot finds documents by what is written **inside** them. Choose a folder once, let CombPilot read it, then
search as often as you like.

## 1. Choose a folder

Select **Choose folder…** and pick the folder to search, for example a OneDrive or SharePoint folder synced to
your computer. Documents in subfolders are included. Turn this off with **⋯ > Include subfolders**.

> **SharePoint libraries:** sync the library first (**Sync** or **Add shortcut to My files** in SharePoint), then
> choose the synced folder in File Explorer. OneDrive must be running so it can download files that are stored
> only in the cloud.

## 2. Index the folder

Select **Index folder**. CombPilot reads every document once and saves an encrypted index on your computer.
A progress bar shows how far it has got. Select **Stop** at any time; documents already read are kept.

- About 600 letters take around 15 seconds. Scanned documents take longer because text recognition is slower.
- Files stored only in OneDrive are downloaded as they are read. This uses disk space. To free it again, right-click
  the folder in File Explorer and choose **Free up space**.
- If OneDrive isn't running, CombPilot says so. Start OneDrive, then select **Update index**.

Later, select **Update index** (or press **F5**) to read new and changed documents. By default this also happens
when CombPilot starts.

## 3. Search

Type in the search box and press **Enter** (or **Ctrl+F** to jump to the box).

| Option | What it does |
|---|---|
| **Exact phrase** | The words in this order. Line breaks, page breaks and extra spaces in documents don't matter. |
| **All of these words** | Every word somewhere in the document. Put "quotes" around a phrase to keep it together, for example `"Phase 2" plan`. |
| **Any of these words** | At least one of the words. |
| File type | Limit results to PDF, Word, Excel, PowerPoint, text or images. |
| Match case | `Phase` does not match `phase`. |
| Whole words | `plan` does not match `planet`. |
| File names | Also match words in file names. |

## 4. Work with results

- Results are sorted by the number of matches. Each shows an extract with the match highlighted.
- Select a result to see **every** match in it on the right.
- **Open** (or double-click, or **Enter**) opens the document in its usual app. **Show in folder** opens File
  Explorer with the file selected. **Copy path** copies the full path, which you can paste into SharePoint or
  File Explorer search.
- **Export** saves the results as a CSV file for Excel. Extracts can contain personal information, so treat the
  file accordingly.

## Files without searchable text

The link under the folder name lists documents CombPilot couldn't search, with the reason. Common reasons:

| Reason | What to do |
|---|---|
| Text recognition (OCR) is turned off | Turn it on in **Settings**, then **Update index**. |
| Stored only in the cloud; OneDrive isn't running | Start OneDrive, then **Update index**. |
| Password-protected | Open the document with its password; CombPilot can't read it. |
| The document contains only pictures, and no text was recognised | The pictures contain no readable text (for example photos). |
| Damaged or not a valid document | The file may be incomplete. Try opening it. |

Text recognition is good but not perfect. A scanned document that doesn't appear in the results may still
contain what you're looking for, especially if the scan is faint or handwritten.

## Settings

- **Read scanned documents and pictures (OCR)**: on by default. Uses the text recognition built into Windows, in
  the language Windows is set to.
- **Update the index when CombPilot starts**: on by default.
- **Theme**: Windows setting, light or dark.
- **Delete indexes…**: removes all extracted text from your computer. Your documents are not affected.
- **Open logs folder**: diagnostic logs (no document text or searches) for troubleshooting.

## Privacy

CombPilot works entirely on your computer and never connects to the internet. See [PRIVACY.md](../PRIVACY.md).
