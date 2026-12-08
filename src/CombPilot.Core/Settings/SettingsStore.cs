// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using CombPilot.Core.Diagnostics;

namespace CombPilot.Core.Settings;

public enum AppTheme
{
    System,
    Light,
    Dark,
}

/// <summary>User preferences. Contains no secrets; the only personal data is the chosen folder path.</summary>
public sealed record AppSettings
{
    public AppTheme Theme { get; init; } = AppTheme.System;

    /// <summary>The folder being searched.</summary>
    public string? Folder { get; init; }

    public bool IncludeSubfolders { get; init; } = true;

    /// <summary>Read scanned PDFs and images with Windows OCR.</summary>
    public bool UseOcr { get; init; } = true;

    /// <summary>Look for new and changed files when the app starts.</summary>
    public bool UpdateIndexOnStart { get; init; } = true;
}

[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(AppSettings))]
internal sealed partial class SettingsJsonContext : JsonSerializerContext;

public interface ISettingsStore
{
    AppSettings Current { get; }

    void Save(AppSettings settings);
}

/// <summary>Stores settings as JSON in %LOCALAPPDATA%\CombPilot. A corrupt file falls back to defaults.</summary>
public sealed class SettingsStore : ISettingsStore
{
    private const long MaxFileBytes = 64 * 1024;
    private readonly AppPaths _paths;
    private readonly ILogger<SettingsStore> _logger;
    private readonly Lock _gate = new();

    public SettingsStore(AppPaths paths, ILogger<SettingsStore> logger)
    {
        _paths = paths;
        _logger = logger;
        Current = Load();
    }

    public AppSettings Current { get; private set; }

    public void Save(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        lock (_gate)
        {
            Directory.CreateDirectory(_paths.Root);
            var temporary = _paths.SettingsFile + ".tmp";
            File.WriteAllText(temporary, JsonSerializer.Serialize(settings, SettingsJsonContext.Default.AppSettings));
            File.Move(temporary, _paths.SettingsFile, overwrite: true);
            Current = settings;
        }
    }

    private AppSettings Load()
    {
        try
        {
            var file = new FileInfo(_paths.SettingsFile);
            if (!file.Exists)
            {
                return new AppSettings();
            }

            if (file.Length > MaxFileBytes)
            {
                Log.SettingsTooLarge(_logger);
                return new AppSettings();
            }

            var settings = JsonSerializer.Deserialize(File.ReadAllText(file.FullName), SettingsJsonContext.Default.AppSettings) ?? new AppSettings();
            if (!Enum.IsDefined(settings.Theme))
            {
                settings = settings with { Theme = AppTheme.System };
            }

            // A folder path from the settings file is only accepted when it is a fully qualified local path.
            if (settings.Folder is not null && !Path.IsPathFullyQualified(settings.Folder))
            {
                settings = settings with { Folder = null };
            }

            return settings;
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException or ArgumentException)
        {
            Log.SettingsUnreadable(_logger, ex);
            return new AppSettings();
        }
    }
}
