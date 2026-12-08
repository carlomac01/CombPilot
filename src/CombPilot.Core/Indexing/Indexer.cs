// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.Extensions.Logging;
using CombPilot.Core.Diagnostics;
using CombPilot.Core.Documents;
using CombPilot.Core.Extraction;

namespace CombPilot.Core.Indexing;

/// <summary>Builds and incrementally updates folder indexes.</summary>
public interface IIndexer
{
    Task<IndexUpdateResult> UpdateAsync(IndexRequest request, IProgress<IndexProgress>? progress, CancellationToken cancellationToken);
}

/// <summary>
/// Reads every new or changed document in the folder and keeps unchanged ones from the previous index. Documents are
/// read in parallel; a cancelled update still saves the work done so far.
/// </summary>
public sealed class Indexer(IExtractionService extraction, IIndexStore store, TimeProvider time, ILogger<Indexer> logger) : IIndexer
{
    public async Task<IndexUpdateResult> UpdateAsync(IndexRequest request, IProgress<IndexProgress>? progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var folder = AppPaths.NormaliseFolder(request.Folder);
        var stopwatch = Stopwatch.StartNew();

        var previous = request.Rebuild ? null : await store.LoadAsync(folder, cancellationToken).ConfigureAwait(false);
        var files = await Task.Run(() => FolderScanner.Scan(folder, request.IncludeSubfolders, cancellationToken), cancellationToken).ConfigureAwait(false);
        var previousByPath = (previous?.Entries ?? []).ToDictionary(e => e.RelativePath, StringComparer.OrdinalIgnoreCase);
        var reuseAllowed = previous?.ExtractorVersion == DocumentIndex.CurrentExtractorVersion;

        var entries = new IndexEntry?[files.Count];
        var toRead = new List<int>();
        for (var i = 0; i < files.Count; i++)
        {
            if (reuseAllowed && previousByPath.TryGetValue(files[i].RelativePath, out var old) && CanReuse(old, files[i], request.Extraction))
            {
                entries[i] = old;
            }
            else
            {
                toRead.Add(i);
            }
        }

        var reused = files.Count - toRead.Count;
        Log.IndexStarted(logger, files.Count, reused, toRead.Count(i => files[i].IsCloudOnly));

        var completed = reused;
        var failed = 0;
        var cloudUnavailable = 0;
        progress?.Report(new IndexProgress(files.Count, completed, reused, 0, null, false));

        var cancelled = false;
        try
        {
            var parallel = new ParallelOptions
            {
                CancellationToken = cancellationToken,
                MaxDegreeOfParallelism = Math.Clamp(Environment.ProcessorCount / 2, 1, 4),
            };
            var failureKinds = new ConcurrentDictionary<string, int>();
            await Parallel.ForEachAsync(toRead, parallel, async (i, token) =>
            {
                var file = files[i];
                var result = await extraction.ExtractAsync(file.FullPath, request.Extraction, token).ConfigureAwait(false);
                entries[i] = new IndexEntry
                {
                    RelativePath = file.RelativePath,
                    Length = file.Length,
                    LastWriteUtcTicks = file.LastWriteUtc.Ticks,
                    Kind = DocumentTypes.FromPath(file.RelativePath),
                    Method = result.Method,
                    Error = result.Error,
                    Detail = result.Detail,
                    OcrEnabled = request.Extraction.UseOcr,
                    Text = result.Text,
                };

                if (result.Method == ExtractionMethod.Failed)
                {
                    Interlocked.Increment(ref failed);
                    if (result.Error == ExtractionError.CloudProviderUnavailable && Interlocked.Increment(ref cloudUnavailable) == 1)
                    {
                        Log.CloudProviderUnavailable(logger);
                    }
                    else if (failureKinds.TryAdd(result.Error.ToString(), 0))
                    {
                        Log.ExtractionFailed(logger, DocumentTypes.DisplayName(entries[i]!.Kind), result.Error.ToString());
                    }
                }

                var done = Interlocked.Increment(ref completed);
                progress?.Report(new IndexProgress(files.Count, done, reused, Volatile.Read(ref failed), file.RelativePath, Volatile.Read(ref cloudUnavailable) > 0));
            }).ConfigureAwait(false);

            // Parallel workers can deliver their reports out of order, so finish with one report of the final totals.
            progress?.Report(new IndexProgress(files.Count, completed, reused, failed, null, cloudUnavailable > 0));
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            cancelled = true;
            Log.IndexCancelled(logger, completed - reused);
        }

        // Files not reached before cancellation keep their previous entry (if any) so nothing already indexed is lost.
        var finalEntries = new List<IndexEntry>(files.Count);
        for (var i = 0; i < files.Count; i++)
        {
            if (entries[i] is { } entry)
            {
                finalEntries.Add(entry);
            }
            else if (previousByPath.TryGetValue(files[i].RelativePath, out var old))
            {
                finalEntries.Add(old);
            }
        }

        var index = new DocumentIndex
        {
            Folder = folder,
            IncludeSubfolders = request.IncludeSubfolders,
            UpdatedUtc = time.GetUtcNow(),
            Entries = finalEntries,
        };

        // Saving is not cancellable: a cancelled update still keeps what it has read.
        await store.SaveAsync(index, CancellationToken.None).ConfigureAwait(false);
        stopwatch.Stop();

        var stats = IndexStatistics.From(index);
        Log.IndexFinished(logger, stopwatch.Elapsed, stats.WithText, stats.ByOcr, stats.NoText, stats.Failed);
        return new IndexUpdateResult(index, completed - reused, reused, cancelled, cloudUnavailable > 0, stopwatch.Elapsed);
    }

    /// <summary>An entry is reused when the file is unchanged and the earlier read has nothing left to gain.</summary>
    internal static bool CanReuse(IndexEntry old, ScannedFile file, ExtractionOptions options)
    {
        if (old.Length != file.Length || old.LastWriteUtcTicks != file.LastWriteUtc.Ticks)
        {
            return false;
        }

        // Failures may be temporary (OneDrive not running, file locked), so they are retried on every update.
        if (old.Method == ExtractionMethod.Failed)
        {
            return false;
        }

        // OCR was off when this was read, and is now on: scanned documents and images can now be read.
        var couldUseOcr = old.Kind is DocumentKind.Image or DocumentKind.Pdf;
        if (couldUseOcr && options.UseOcr && !old.OcrEnabled && (old.Method == ExtractionMethod.NoText || old.Detail is not null))
        {
            return false;
        }

        return true;
    }
}
