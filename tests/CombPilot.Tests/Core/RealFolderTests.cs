// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using Microsoft.Extensions.Logging.Abstractions;
using CombPilot.Core;
using CombPilot.Core.Extraction;
using CombPilot.Core.Indexing;
using CombPilot.Core.Ocr;
using CombPilot.Core.Search;

namespace CombPilot.Tests.Core;

/// <summary>
/// Opt-in end-to-end check against a real folder on this computer. Nothing from the folder is stored in the repository:
/// set COMBPILOT_TEST_FOLDER, COMBPILOT_TEST_PHRASE and (optionally) COMBPILOT_TEST_EXPECTED (a file name that must match).
/// The index is written to a temporary data folder and deleted afterwards.
/// </summary>
public sealed class RealFolderTests : IDisposable
{
    private readonly TempDirectory _data = new();

    public void Dispose() => _data.Dispose();

    [Fact]
    public async Task RealFolder_IsIndexedAndSearched()
    {
        var folder = Environment.GetEnvironmentVariable("COMBPILOT_TEST_FOLDER");
        var phrase = Environment.GetEnvironmentVariable("COMBPILOT_TEST_PHRASE");
        Assert.SkipWhen(string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(phrase), "Set COMBPILOT_TEST_FOLDER and COMBPILOT_TEST_PHRASE to run.");

        using var ocr = new WindowsOcrService(NullLogger<WindowsOcrService>.Instance);
        var store = new IndexStore(new AppPaths(_data.Path), new WindowsDataProtector(), NullLogger<IndexStore>.Instance);
        var indexer = new Indexer(new ExtractionService(ocr), store, TimeProvider.System, NullLogger<Indexer>.Instance);

        var update = await indexer.UpdateAsync(new IndexRequest(folder!, true, new ExtractionOptions()), null, TestContext.Current.CancellationToken);
        var stats = IndexStatistics.From(update.Index);
        var results = new SearchEngine().Search(update.Index, phrase!, new SearchOptions(), TestContext.Current.CancellationToken);

        TestContext.Current.SendDiagnosticMessage(
            $"Indexed {stats.Total} in {update.Elapsed}: {stats.WithText} text, {stats.ByOcr} OCR, {stats.NoText} no text, {stats.Failed} failed. " +
            $"'{phrase}' found in {results.Hits.Count}: {string.Join(", ", results.Hits.Select(h => h.Entry.RelativePath))}");
        foreach (var failure in update.Index.Entries.Where(e => !e.HasText))
        {
            TestContext.Current.SendDiagnosticMessage($"  not searchable: {failure.RelativePath} ({failure.Kind}, {failure.Method}, {failure.Error}) {failure.Detail}");
        }

        Assert.False(update.CloudProviderUnavailable, "OneDrive must be running.");
        var expected = Environment.GetEnvironmentVariable("COMBPILOT_TEST_EXPECTED");
        if (!string.IsNullOrEmpty(expected))
        {
            Assert.Contains(results.Hits, h => h.Entry.FileName.Equals(expected, StringComparison.OrdinalIgnoreCase));
        }
    }
}
