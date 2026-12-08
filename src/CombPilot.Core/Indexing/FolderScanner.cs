// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using System.IO.Enumeration;
using CombPilot.Core.Documents;
using CombPilot.Core.Extraction;

namespace CombPilot.Core.Indexing;

/// <summary>A supported document found in the folder.</summary>
public sealed record ScannedFile(string FullPath, string RelativePath, long Length, DateTime LastWriteUtc, bool IsCloudOnly);

/// <summary>Lists the supported documents in a folder without opening (or downloading) them.</summary>
public static class FolderScanner
{
    public static IReadOnlyList<ScannedFile> Scan(string folder, bool includeSubfolders, CancellationToken cancellationToken)
    {
        var root = AppPaths.NormaliseFolder(folder);
        if (!Directory.Exists(root))
        {
            throw new DirectoryNotFoundException($"The folder '{root}' does not exist.");
        }

        var options = new EnumerationOptions
        {
            RecurseSubdirectories = includeSubfolders,
            IgnoreInaccessible = true,
            AttributesToSkip = FileAttributes.System | FileAttributes.Hidden | FileAttributes.Temporary,
            ReturnSpecialDirectories = false,
        };

        var enumerable = new FileSystemEnumerable<ScannedFile>(
            root,
            (ref FileSystemEntry entry) =>
            {
                var fullPath = entry.ToFullPath();
                return new ScannedFile(
                    fullPath,
                    Path.GetRelativePath(root, fullPath),
                    entry.Length,
                    entry.LastWriteTimeUtc.UtcDateTime,
                    CloudFiles.IsCloudOnly(entry.Attributes));
            },
            options)
        {
            ShouldIncludePredicate = (ref FileSystemEntry entry) =>
                !entry.IsDirectory
                && !entry.FileName.StartsWith("~$", StringComparison.Ordinal) // Office lock files
                && DocumentTypes.IsSupported(entry.FileName.ToString()),

            // Follow ordinary folders (including OneDrive cloud folders) but not symbolic links or junctions, which
            // could lead outside the chosen folder or into a loop.
            ShouldRecursePredicate = (ref FileSystemEntry entry) =>
                (entry.Attributes & FileAttributes.ReparsePoint) == 0 || new DirectoryInfo(entry.ToFullPath()).LinkTarget is null,
        };

        var files = new List<ScannedFile>();
        foreach (var file in enumerable)
        {
            cancellationToken.ThrowIfCancellationRequested();
            files.Add(file);
        }

        files.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.RelativePath, b.RelativePath));
        return files;
    }
}
