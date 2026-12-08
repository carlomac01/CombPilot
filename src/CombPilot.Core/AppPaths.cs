// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using System.Reflection;
using System.Security.Cryptography;
using System.Text;

namespace CombPilot.Core;

/// <summary>
/// Per-user application folders. Everything lives under %LOCALAPPDATA%\CombPilot, which only the signed-in user
/// (and administrators) can read or write.
/// </summary>
public sealed class AppPaths
{
    /// <summary>Environment variable that relocates the data folder (used for isolated UI tests).</summary>
    public const string DataDirectoryVariable = "COMBPILOT_DATA_DIR";

    public AppPaths(string? root = null)
    {
        Root = root ?? ResolveDefaultRoot();
    }

    private static string ResolveDefaultRoot()
    {
        var overridden = Environment.GetEnvironmentVariable(DataDirectoryVariable);
        return !string.IsNullOrWhiteSpace(overridden) && Path.IsPathFullyQualified(overridden)
            ? Path.GetFullPath(overridden)
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CombPilot");
    }

    public string Root { get; }

    public string IndexDirectory => Path.Combine(Root, "Index");

    public string LogsDirectory => Path.Combine(Root, "Logs");

    public string SettingsFile => Path.Combine(Root, "settings.json");

    /// <summary>
    /// The index file for a folder. The file name is a hash of the normalised folder path, so the folder name (which
    /// may itself be sensitive) is not visible in the file system.
    /// </summary>
    public string IndexFileFor(string folder)
    {
        var normalised = NormaliseFolder(folder).ToUpperInvariant();
        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(normalised));
        return Path.Combine(IndexDirectory, Convert.ToHexStringLower(hash)[..32] + IndexFileExtension);
    }

    public const string IndexFileExtension = ".cpidx";

    /// <summary>Full path without a trailing separator, for consistent comparisons and hashing.</summary>
    public static string NormaliseFolder(string folder)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(folder);
        return Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
    }
}

/// <summary>Product information.</summary>
public static class AppInfo
{
    public const string ProductName = "CombPilot";

    public static string Version { get; } = GetVersion();

    private static string GetVersion()
    {
        var version = typeof(AppInfo).Assembly.GetName().Version ?? new Version(0, 0, 0);
        return version.ToString(3);
    }

    public static string? InformationalVersion =>
        typeof(AppInfo).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
}
