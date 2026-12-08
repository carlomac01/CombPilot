// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using CombPilot.Core;
using CombPilot.Core.Documents;
using CombPilot.Core.Extraction;
using CombPilot.Core.Indexing;
using CombPilot.Core.Settings;

namespace CombPilot.Tests.Core;

public sealed class IndexStoreTests : IDisposable
{
    private readonly TempDirectory _data = new();
    private readonly AppPaths _paths;
    private readonly IndexStore _store;

    public IndexStoreTests()
    {
        _paths = new AppPaths(_data.Path);
        _store = new IndexStore(_paths, new WindowsDataProtector(), NullLogger<IndexStore>.Instance);
    }

    public void Dispose() => _data.Dispose();

    private static DocumentIndex Sample(string folder) => Documents.Index(folder, Documents.Entry("letter.pdf", "Confidential Phase 2 Review letter"));

    [Fact]
    public async Task SaveAndLoad_RoundTrips()
    {
        var token = TestContext.Current.CancellationToken;
        await _store.SaveAsync(Sample(@"C:\Letters"), token);

        var loaded = await _store.LoadAsync(@"c:\letters\", token);

        Assert.NotNull(loaded);
        Assert.Equal("Confidential Phase 2 Review letter", Assert.Single(loaded.Entries).Text);
    }

    [Fact]
    public async Task IndexFile_IsEncrypted_AndDoesNotRevealTheFolderName()
    {
        await _store.SaveAsync(Sample(@"C:\Private Letters"), TestContext.Current.CancellationToken);

        var file = Assert.Single(Directory.GetFiles(_paths.IndexDirectory));
        Assert.DoesNotContain("Private", Path.GetFileName(file), StringComparison.OrdinalIgnoreCase);
        var raw = File.ReadAllBytes(file);
        var latin = Encoding.Latin1.GetString(raw);
        var utf16 = Encoding.Unicode.GetString(raw);
        Assert.DoesNotContain("Confidential", latin, StringComparison.Ordinal);
        Assert.DoesNotContain("Confidential", utf16, StringComparison.Ordinal);
        Assert.DoesNotContain("Private Letters", latin, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TamperedFile_IsIgnored()
    {
        var token = TestContext.Current.CancellationToken;
        await _store.SaveAsync(Sample(@"C:\Letters"), token);
        var file = _paths.IndexFileFor(@"C:\Letters");
        var bytes = File.ReadAllBytes(file);
        bytes[^10] ^= 0xFF;
        File.WriteAllBytes(file, bytes);

        Assert.Null(await _store.LoadAsync(@"C:\Letters", token));
    }

    [Fact]
    public async Task Delete_And_DeleteAll_RemoveFiles()
    {
        var token = TestContext.Current.CancellationToken;
        await _store.SaveAsync(Sample(@"C:\A"), token);
        await _store.SaveAsync(Sample(@"C:\B"), token);
        Assert.True(_store.TotalSize() > 0);

        _store.Delete(@"C:\A");
        Assert.Null(await _store.LoadAsync(@"C:\A", token));
        Assert.NotNull(await _store.LoadAsync(@"C:\B", token));

        _store.DeleteAll();
        Assert.Equal(0, _store.TotalSize());
    }

    [Theory]
    [InlineData(@"letter.pdf", true)]
    [InlineData(@"Sub\letter.pdf", true)]
    [InlineData(@"..\outside.pdf", false)]
    [InlineData(@"Sub\..\..\outside.pdf", false)]
    [InlineData(@"C:\Windows\notepad.exe", false)]
    [InlineData(@"\\server\share\x.pdf", false)]
    [InlineData("", false)]
    public void EntriesFromDisk_MustStayInsideTheFolder(string relativePath, bool expected)
    {
        Assert.Equal(expected, IndexStore.IsSafeEntry(new IndexEntry { RelativePath = relativePath }));
    }
}

public sealed class FolderScannerTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public void Scan_ListsSupportedFiles_AndSkipsLockAndHiddenFiles()
    {
        _temp.WriteText("a.pdf", "x");
        _temp.WriteText("b.txt", "x");
        _temp.WriteText("program.exe", "x");
        _temp.WriteText("~$locked.docx", "x");
        var hidden = _temp.WriteText("hidden.txt", "x");
        File.SetAttributes(hidden, FileAttributes.Hidden);
        _temp.WriteText(@"Sub\c.docx", "x");

        var all = FolderScanner.Scan(_temp.Path, includeSubfolders: true, CancellationToken.None);
        var top = FolderScanner.Scan(_temp.Path, includeSubfolders: false, CancellationToken.None);

        Assert.Equal(["a.pdf", "b.txt", @"Sub\c.docx"], all.Select(f => f.RelativePath));
        Assert.Equal(["a.pdf", "b.txt"], top.Select(f => f.RelativePath));
    }

    [Fact]
    public void Scan_MissingFolder_Throws()
    {
        Assert.Throws<DirectoryNotFoundException>(() => FolderScanner.Scan(_temp.Combine("missing"), true, CancellationToken.None));
    }

    [Fact]
    public void CloudOnlyAttributes_AreDetected()
    {
        Assert.True(CloudFiles.IsCloudOnly((FileAttributes)0x00400000 | FileAttributes.Archive));
        Assert.True(CloudFiles.IsCloudOnly(FileAttributes.Offline));
        Assert.False(CloudFiles.IsCloudOnly(FileAttributes.Archive | FileAttributes.ReparsePoint));
    }

    [Fact]
    public void CloudErrors_AreRecognised()
    {
        var notRunning = new IOException("The cloud file provider is not running.", unchecked((int)0x8007016A));
        var other = new IOException("Disk full", unchecked((int)0x80070070));

        Assert.True(CloudFiles.IsCloudError(notRunning));
        Assert.True(CloudFiles.IsProviderNotRunning(notRunning));
        Assert.False(CloudFiles.IsCloudError(other));
    }
}

public sealed class IndexerTests : IDisposable
{
    private readonly TempDirectory _folder = new();
    private readonly TempDirectory _data = new();
    private readonly IndexStore _store;
    private readonly CountingExtractionService _extraction = new(new ExtractionService(new FakeOcrService("ocr text")));
    private readonly Indexer _indexer;

    public IndexerTests()
    {
        _store = new IndexStore(new AppPaths(_data.Path), new WindowsDataProtector(), NullLogger<IndexStore>.Instance);
        _indexer = new Indexer(_extraction, _store, TimeProvider.System, NullLogger<Indexer>.Instance);
    }

    public void Dispose()
    {
        _folder.Dispose();
        _data.Dispose();
    }

    private Task<IndexUpdateResult> Update(bool useOcr = true, bool rebuild = false) =>
        _indexer.UpdateAsync(new IndexRequest(_folder.Path, true, new ExtractionOptions { UseOcr = useOcr }, rebuild), null, TestContext.Current.CancellationToken);

    [Fact]
    public async Task FirstUpdate_ReadsEverything_SecondReusesUnchangedFiles()
    {
        _folder.WriteText("one.txt", "Phase 2 Review");
        _folder.WriteBytes("two.docx", Documents.Docx(Documents.Paragraph("Plan letter")));

        var first = await Update();
        var second = await Update();

        Assert.Equal(2, first.Read);
        Assert.Equal(0, second.Read);
        Assert.Equal(2, second.Reused);
        Assert.Equal(2, _extraction.Calls);
        Assert.Equal(2, IndexStatistics.From(second.Index).WithText);
    }

    [Fact]
    public async Task ChangedAddedAndDeletedFiles_AreHandled()
    {
        var changed = _folder.WriteText("changed.txt", "old");
        var deleted = _folder.WriteText("deleted.txt", "gone soon");
        await Update();

        File.WriteAllText(changed, "new text");
        File.SetLastWriteTimeUtc(changed, DateTime.UtcNow.AddMinutes(1));
        File.Delete(deleted);
        _folder.WriteText("added.txt", "fresh");

        var result = await Update();

        Assert.Equal(2, result.Read);
        Assert.Equal(["added.txt", "changed.txt"], result.Index.Entries.Select(e => e.RelativePath).Order());
        Assert.Equal("new text", result.Index.Entries.Single(e => e.RelativePath == "changed.txt").Text);
    }

    [Fact]
    public async Task Rebuild_ReadsEverythingAgain()
    {
        _folder.WriteText("one.txt", "text");
        await Update();
        var result = await Update(rebuild: true);
        Assert.Equal(1, result.Read);
    }

    [Fact]
    public async Task TurningOcrOn_RereadsImagesThatHadNoText()
    {
        _folder.WriteBytes("scan.png", Documents.RenderTextPng("x", 40, 40, 20));
        _folder.WriteText("plain.txt", "text");

        var withoutOcr = await Update(useOcr: false);
        var withOcr = await Update(useOcr: true);

        Assert.Equal(ExtractionMethod.NoText, withoutOcr.Index.Entries.Single(e => e.Kind == DocumentKind.Image).Method);
        Assert.Equal(1, withOcr.Read);
        Assert.Equal(ExtractionMethod.Ocr, withOcr.Index.Entries.Single(e => e.Kind == DocumentKind.Image).Method);
    }

    [Fact]
    public async Task FailedFiles_AreRetriedOnTheNextUpdate()
    {
        _folder.WriteBytes("broken.docx", "not a zip"u8.ToArray());
        var first = await Update();
        var second = await Update();

        Assert.Equal(ExtractionMethod.Failed, Assert.Single(first.Index.Entries).Method);
        Assert.Equal(1, second.Read);
    }

    [Fact]
    public async Task Cancellation_SavesWhatWasAlreadyIndexed()
    {
        for (var i = 0; i < 40; i++)
        {
            _folder.WriteText($"file{i:00}.txt", $"document {i}");
        }

        using var cts = new CancellationTokenSource();
        _extraction.CancelAfter(5, cts);

        var result = await _indexer.UpdateAsync(new IndexRequest(_folder.Path, true, new ExtractionOptions()), null, cts.Token);

        Assert.True(result.Cancelled);
        Assert.InRange(result.Index.Entries.Count, 1, 39);
        var saved = await _store.LoadAsync(_folder.Path, TestContext.Current.CancellationToken);
        Assert.Equal(result.Index.Entries.Count, saved!.Entries.Count);
    }

    [Fact]
    public async Task Progress_IsReported()
    {
        _folder.WriteText("a.txt", "a");
        _folder.WriteText("b.txt", "b");
        var reports = new List<IndexProgress>();
        var progress = new SynchronousProgress<IndexProgress>(reports.Add);

        await _indexer.UpdateAsync(new IndexRequest(_folder.Path, true, new ExtractionOptions()), progress, TestContext.Current.CancellationToken);

        Assert.Equal(2, reports[^1].Completed);
        Assert.Equal(2, reports[^1].Total);
    }

    private sealed class SynchronousProgress<T>(Action<T> handler) : IProgress<T>
    {
        private readonly Lock _gate = new();

        public void Report(T value)
        {
            lock (_gate)
            {
                handler(value);
            }
        }
    }

    private sealed class CountingExtractionService(IExtractionService inner) : IExtractionService
    {
        private int _calls;
        private int _cancelAfter = int.MaxValue;
        private CancellationTokenSource? _cts;

        public int Calls => _calls;

        public void CancelAfter(int calls, CancellationTokenSource cts)
        {
            _cancelAfter = calls;
            _cts = cts;
        }

        public Task<ExtractionResult> ExtractAsync(string path, ExtractionOptions options, CancellationToken cancellationToken)
        {
            if (Interlocked.Increment(ref _calls) >= _cancelAfter)
            {
                _cts?.Cancel();
            }

            return inner.ExtractAsync(path, options, cancellationToken);
        }
    }
}

public sealed class SettingsStoreTests : IDisposable
{
    private readonly TempDirectory _data = new();

    public void Dispose() => _data.Dispose();

    [Fact]
    public void MissingFile_GivesDefaults_AndSaveRoundTrips()
    {
        var paths = new AppPaths(_data.Path);
        var store = new SettingsStore(paths, NullLogger<SettingsStore>.Instance);
        Assert.True(store.Current.UseOcr);
        Assert.Null(store.Current.Folder);

        store.Save(store.Current with { Folder = @"C:\Letters", Theme = AppTheme.Dark, UseOcr = false });
        var reloaded = new SettingsStore(paths, NullLogger<SettingsStore>.Instance);

        Assert.Equal(@"C:\Letters", reloaded.Current.Folder);
        Assert.Equal(AppTheme.Dark, reloaded.Current.Theme);
        Assert.False(reloaded.Current.UseOcr);
    }

    [Theory]
    [InlineData("{ not json")]
    [InlineData("{\"Folder\":\"relative\\\\path\"}")]
    [InlineData("{\"Theme\":\"Purple\"}")]
    public void InvalidSettings_FallBackSafely(string content)
    {
        _data.WriteText("settings.json", content);
        var store = new SettingsStore(new AppPaths(_data.Path), NullLogger<SettingsStore>.Instance);
        Assert.Null(store.Current.Folder);
        Assert.Equal(AppTheme.System, store.Current.Theme);
    }
}
