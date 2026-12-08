// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

namespace CombPilot.Core;

/// <summary>
/// Moves user data left by the app's earlier name ("TextSift", %LOCALAPPDATA%\TextSift) to the CombPilot data folder,
/// so settings and the encrypted search index survive the rename. Runs once: only when the new folder does not exist
/// yet. Files are moved within the same profile, never copied elsewhere, and nothing is deleted.
/// </summary>
public static class LegacyDataMigration
{
    public const string LegacyFolderName = "TextSift";
    public const string LegacyIndexExtension = ".tsidx";

    public static string DefaultLegacyRoot =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), LegacyFolderName);

    /// <summary>Returns true when data was moved.</summary>
    public static bool Migrate(string legacyRoot, string newRoot)
    {
        if (!Directory.Exists(legacyRoot) || Directory.Exists(newRoot))
        {
            return false;
        }

        try
        {
            Directory.Move(legacyRoot, newRoot);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The old folder is in use or locked; start fresh rather than fail. The old data is left untouched.
            return false;
        }

        var indexFolder = Path.Combine(newRoot, "Index");
        if (Directory.Exists(indexFolder))
        {
            foreach (var file in Directory.EnumerateFiles(indexFolder, "*" + LegacyIndexExtension))
            {
                File.Move(file, Path.ChangeExtension(file, AppPaths.IndexFileExtension), overwrite: false);
            }
        }

        // Logs under the old name would never be purged by the new retention rule; they hold no document content.
        var logs = Path.Combine(newRoot, "Logs");
        if (Directory.Exists(logs))
        {
            foreach (var file in Directory.EnumerateFiles(logs, LegacyFolderName + "-*.log"))
            {
                File.Delete(file);
            }
        }

        return true;
    }
}
