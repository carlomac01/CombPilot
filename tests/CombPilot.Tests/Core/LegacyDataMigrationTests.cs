// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using Microsoft.Extensions.Logging.Abstractions;
using CombPilot.Core;
using CombPilot.Core.Indexing;

namespace CombPilot.Tests.Core;

public sealed class LegacyDataMigrationTests : IDisposable
{
    private readonly TempDirectory _temp = new();

    public void Dispose() => _temp.Dispose();

    [Fact]
    public async Task OldDataFolder_IsMoved_AndItsIndexStillLoads()
    {
        var token = TestContext.Current.CancellationToken;
        var legacyRoot = _temp.Combine("TextSift");
        var newRoot = _temp.Combine("CombPilot");

        // Write an index the way the old version did: same format, old header and file extension.
        var legacyPaths = new AppPaths(legacyRoot);
        await new IndexStore(legacyPaths, new WindowsDataProtector(), NullLogger<IndexStore>.Instance)
            .SaveAsync(Documents.Index(@"C:\Letters", Documents.Entry("a.pdf", "Phase 2 Review")), token);
        var saved = legacyPaths.IndexFileFor(@"C:\Letters");
        var bytes = File.ReadAllBytes(saved);
        "TSIX"u8.CopyTo(bytes);
        File.Delete(saved);
        File.WriteAllBytes(Path.ChangeExtension(saved, LegacyDataMigration.LegacyIndexExtension), bytes);
        _temp.WriteText(@"TextSift\settings.json", "{\"Folder\":\"C:\\\\Letters\"}");
        _temp.WriteText(@"TextSift\Logs\TextSift-20261106.log", "old log");

        Assert.True(LegacyDataMigration.Migrate(legacyRoot, newRoot));

        Assert.False(Directory.Exists(legacyRoot));
        Assert.True(File.Exists(Path.Combine(newRoot, "settings.json")));
        Assert.Empty(Directory.GetFiles(Path.Combine(newRoot, "Logs")));
        var store = new IndexStore(new AppPaths(newRoot), new WindowsDataProtector(), NullLogger<IndexStore>.Instance);
        var index = await store.LoadAsync(@"C:\Letters", token);
        Assert.Equal("Phase 2 Review", Assert.Single(index!.Entries).Text);
    }

    [Fact]
    public void ExistingNewFolder_IsNeverOverwritten()
    {
        _temp.WriteText(@"TextSift\settings.json", "old");
        _temp.WriteText(@"CombPilot\settings.json", "new");

        Assert.False(LegacyDataMigration.Migrate(_temp.Combine("TextSift"), _temp.Combine("CombPilot")));
        Assert.Equal("new", File.ReadAllText(_temp.Combine("CombPilot", "settings.json")));
        Assert.True(File.Exists(_temp.Combine("TextSift", "settings.json")));
    }

    [Fact]
    public void NoOldFolder_DoesNothing()
    {
        Assert.False(LegacyDataMigration.Migrate(_temp.Combine("TextSift"), _temp.Combine("CombPilot")));
        Assert.False(Directory.Exists(_temp.Combine("CombPilot")));
    }
}
