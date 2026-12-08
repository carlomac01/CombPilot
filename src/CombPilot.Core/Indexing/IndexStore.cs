// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Logging;
using CombPilot.Core.Diagnostics;
using Windows.Security.Cryptography;
using Windows.Security.Cryptography.DataProtection;

namespace CombPilot.Core.Indexing;

/// <summary>Encrypts data so only the current Windows user can decrypt it.</summary>
public interface IDataProtector
{
    Task<byte[]> ProtectAsync(byte[] data, CancellationToken cancellationToken);

    Task<byte[]> UnprotectAsync(byte[] data, CancellationToken cancellationToken);
}

/// <summary>
/// Windows Data Protection (DPAPI) bound to the current user account. The key is managed by Windows; nothing secret is
/// stored by CombPilot. Protected data also carries an integrity check, so tampered files fail to decrypt.
/// </summary>
public sealed class WindowsDataProtector : IDataProtector
{
    private const string Descriptor = "LOCAL=user";

    public async Task<byte[]> ProtectAsync(byte[] data, CancellationToken cancellationToken)
    {
        var provider = new DataProtectionProvider(Descriptor);
        var result = await provider.ProtectAsync(CryptographicBuffer.CreateFromByteArray(data)).AsTask(cancellationToken).ConfigureAwait(false);
        CryptographicBuffer.CopyToByteArray(result, out var bytes);
        return bytes;
    }

    public async Task<byte[]> UnprotectAsync(byte[] data, CancellationToken cancellationToken)
    {
        // The descriptor is read from the protected data; the parameterless provider is required for decryption.
        var provider = new DataProtectionProvider();
        var result = await provider.UnprotectAsync(CryptographicBuffer.CreateFromByteArray(data)).AsTask(cancellationToken).ConfigureAwait(false);
        CryptographicBuffer.CopyToByteArray(result, out var bytes);
        return bytes ?? [];
    }
}

/// <summary>Loads and saves folder indexes.</summary>
public interface IIndexStore
{
    Task<DocumentIndex?> LoadAsync(string folder, CancellationToken cancellationToken);

    Task SaveAsync(DocumentIndex index, CancellationToken cancellationToken);

    void Delete(string folder);

    void DeleteAll();

    /// <summary>Total size of all index files, in bytes.</summary>
    long TotalSize();
}

[JsonSourceGenerationOptions(UseStringEnumConverter = true)]
[JsonSerializable(typeof(DocumentIndex))]
internal sealed partial class IndexJsonContext : JsonSerializerContext;

/// <summary>
/// Stores each folder's index in %LOCALAPPDATA%\CombPilot\Index as Brotli-compressed JSON encrypted with DPAPI. The
/// extracted text can contain personal information, so it is never written to disk unencrypted.
/// </summary>
public sealed class IndexStore(AppPaths paths, IDataProtector protector, ILogger<IndexStore> logger) : IIndexStore
{
    private static readonly byte[] Magic = "CPIX"u8.ToArray();

    // Header written under the app's earlier name (TextSift); the format is otherwise identical. Rewritten as CPIX on
    // the next save.
    private static readonly byte[] LegacyMagic = "TSIX"u8.ToArray();
    private const byte FileVersion = 1;
    private const long MaxFileBytes = 2L * 1024 * 1024 * 1024 - 1;

    public async Task<DocumentIndex?> LoadAsync(string folder, CancellationToken cancellationToken)
    {
        var normalised = AppPaths.NormaliseFolder(folder);
        var file = new FileInfo(paths.IndexFileFor(normalised));
        if (!file.Exists)
        {
            return null;
        }

        try
        {
            if (file.Length > MaxFileBytes || file.Length < Magic.Length + 2)
            {
                throw new InvalidDataException("Unexpected index file size.");
            }

            var bytes = await File.ReadAllBytesAsync(file.FullName, cancellationToken).ConfigureAwait(false);
            var header = bytes.AsSpan(0, Magic.Length);
            if (!(header.SequenceEqual(Magic) || header.SequenceEqual(LegacyMagic)) || bytes[Magic.Length] != FileVersion)
            {
                throw new InvalidDataException("Unrecognised index file.");
            }

            var plain = await protector.UnprotectAsync(bytes[(Magic.Length + 1)..], cancellationToken).ConfigureAwait(false);
            using var input = new BrotliStream(new MemoryStream(plain), CompressionMode.Decompress);
            var index = await JsonSerializer.DeserializeAsync(input, IndexJsonContext.Default.DocumentIndex, cancellationToken).ConfigureAwait(false);

            // An index for a different folder (hash collision or a copied file) or an older format is not used.
            if (index is null
                || index.FormatVersion != DocumentIndex.CurrentFormatVersion
                || !string.Equals(AppPaths.NormaliseFolder(index.Folder), normalised, StringComparison.OrdinalIgnoreCase))
            {
                return null;
            }

            return index with { Folder = normalised, Entries = index.Entries.Where(IsSafeEntry).ToList() };
        }
        catch (Exception ex) when (ex is JsonException or InvalidDataException or IOException or UnauthorizedAccessException or COMException or ArgumentException)
        {
            Log.IndexUnreadable(logger, ex.GetType().Name);
            return null;
        }
    }

    public async Task SaveAsync(DocumentIndex index, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(index);
        Directory.CreateDirectory(paths.IndexDirectory);

        byte[] compressed;
        using (var buffer = new MemoryStream())
        {
            await using (var brotli = new BrotliStream(buffer, CompressionLevel.Fastest, leaveOpen: true))
            {
                await JsonSerializer.SerializeAsync(brotli, index, IndexJsonContext.Default.DocumentIndex, cancellationToken).ConfigureAwait(false);
            }

            compressed = buffer.ToArray();
        }

        var protectedBytes = await protector.ProtectAsync(compressed, cancellationToken).ConfigureAwait(false);
        var target = paths.IndexFileFor(index.Folder);
        var temporary = target + ".tmp";
        await using (var output = new FileStream(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            await output.WriteAsync(Magic, cancellationToken).ConfigureAwait(false);
            output.WriteByte(FileVersion);
            await output.WriteAsync(protectedBytes, cancellationToken).ConfigureAwait(false);
        }

        File.Move(temporary, target, overwrite: true);
        Log.IndexSaved(logger, index.Entries.Count, Magic.Length + 1 + protectedBytes.Length);
    }

    public void Delete(string folder)
    {
        var file = paths.IndexFileFor(folder);
        if (File.Exists(file))
        {
            File.Delete(file);
        }
    }

    public void DeleteAll()
    {
        if (!Directory.Exists(paths.IndexDirectory))
        {
            return;
        }

        foreach (var file in Directory.EnumerateFiles(paths.IndexDirectory, "*" + AppPaths.IndexFileExtension + "*"))
        {
            File.Delete(file);
        }
    }

    public long TotalSize() =>
        Directory.Exists(paths.IndexDirectory)
            ? Directory.EnumerateFiles(paths.IndexDirectory, "*" + AppPaths.IndexFileExtension).Sum(f => new FileInfo(f).Length)
            : 0;

    /// <summary>Relative paths read from disk must stay inside the indexed folder.</summary>
    internal static bool IsSafeEntry(IndexEntry entry) =>
        !string.IsNullOrWhiteSpace(entry.RelativePath)
        && !Path.IsPathRooted(entry.RelativePath)
        && !entry.RelativePath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).Any(segment => segment is ".." or ".")
        && entry.RelativePath.IndexOfAny(Path.GetInvalidPathChars()) < 0;
}
