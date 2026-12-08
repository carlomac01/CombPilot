// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using CombPilot.Presentation.Services;
using CombPilot.Presentation.ViewModels;

namespace CombPilot.Tests.Presentation;

public sealed class DocumentViewModelTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "CombPilotDocTests", Guid.NewGuid().ToString("N")[..10]);
    private readonly RecordingNavigation _navigation = new();
    private readonly RecordingShell _shell = new();

    public DocumentViewModelTests() => Directory.CreateDirectory(_folder);

    private sealed class RecordingNavigation : INavigationService
    {
        public List<AppDocument> Documents { get; } = [];

        public int BackRequests { get; private set; }

        public void ShowDocument(AppDocument document) => Documents.Add(document);

        public void GoBack() => BackRequests++;
    }

    private sealed class RecordingShell : IShellService
    {
        public List<string> Calls { get; } = [];

        public void OpenDocument(string path) => Calls.Add("document:" + path);

        public void RevealFile(string path) => Calls.Add("reveal:" + path);

        public void OpenFolder(string path) => Calls.Add("folder:" + path);

        public void OpenUri(Uri uri) => Calls.Add("uri:" + uri.AbsoluteUri);
    }

    private DocumentViewModel Create() => new(_navigation, _shell) { BaseDirectory = _folder };

    [Fact]
    public void Load_ReadsShippedDocument()
    {
        File.WriteAllText(Path.Combine(_folder, "PRIVACY.md"), "# Privacy statement\n\nNothing leaves this computer.");
        var vm = Create();

        vm.Load(AppDocument.Privacy);

        Assert.False(vm.HasError);
        Assert.Equal(string.Empty, vm.ErrorText);
        Assert.True(vm.IsMarkdown);
        Assert.Equal("Privacy statement", vm.Title);
        Assert.Contains("Nothing leaves this computer.", vm.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Load_ReportsMissingDocumentThroughNonNullProperties()
    {
        var vm = Create();

        vm.Load(AppDocument.Licence);

        Assert.True(vm.HasError);
        Assert.Contains("LICENSE", vm.ErrorText, StringComparison.Ordinal);
        Assert.Equal(string.Empty, vm.Text);
    }

    [Fact]
    public void Load_RefusesOversizedDocument()
    {
        File.WriteAllText(Path.Combine(_folder, "NOTICE"), new string('x', 3 * 1024 * 1024));
        var vm = Create();

        vm.Load(AppDocument.Notice);

        Assert.Contains("too large", vm.Error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("LICENSE", "LICENSE")]
    [InlineData("./PRIVACY.md#what-is-stored", "PRIVACY.md")]
    [InlineData("dependencies.md", "DEPENDENCIES.md")]
    [InlineData("docs/THREAT-MODEL.md", null)]
    [InlineData("https://example.com/LICENSE", null)]
    [InlineData("", null)]
    public void FromLink_MapsOnlyShippedDocuments(string link, string? expected) =>
        Assert.Equal(expected, AppDocument.FromLink(link)?.FileName);

    [Fact]
    public void OpenLink_RoutesDocumentsInAppAndOnlyHttpsToBrowser()
    {
        var vm = Create();

        vm.OpenLink("THIRD-PARTY-NOTICES.md");
        vm.OpenLink("https://github.com/UglyToad/PdfPig");
        vm.OpenLink("http://insecure.example.com");
        vm.OpenLink("file:///C:/Windows/win.ini");
        vm.OpenLink("docs/ARCHITECTURE.md");

        Assert.Equal([AppDocument.ThirdPartyNotices], _navigation.Documents);
        Assert.Equal(["uri:https://github.com/UglyToad/PdfPig"], _shell.Calls);
    }

    [Theory]
    [InlineData("PRIVACY.md", true)]
    [InlineData("https://learn.microsoft.com", true)]
    [InlineData("http://example.com", false)]
    [InlineData("docs/ARCHITECTURE.md", false)]
    [InlineData("javascript:alert(1)", false)]
    public void CanOpenLink_OnlyAllowsShippedDocumentsAndHttps(string link, bool expected) =>
        Assert.Equal(expected, DocumentViewModel.CanOpenLink(link));

    [Fact]
    public void Commands_RevealFileAndGoBack()
    {
        var vm = Create();
        vm.Load(AppDocument.Licence);

        vm.ShowInFolderCommand.Execute(null);
        vm.GoBackCommand.Execute(null);

        Assert.Equal(["reveal:" + Path.Combine(_folder, "LICENSE")], _shell.Calls);
        Assert.Equal(1, _navigation.BackRequests);
    }

    [Fact]
    public void AboutPage_OpensEachDocumentInApp()
    {
        var about = new AboutViewModel(_navigation);

        about.OpenLicenceCommand.Execute(null);
        about.OpenNoticeCommand.Execute(null);
        about.OpenNoticesCommand.Execute(null);
        about.OpenDependenciesCommand.Execute(null);
        about.OpenPrivacyCommand.Execute(null);

        Assert.Equal(
            [AppDocument.Licence, AppDocument.Notice, AppDocument.ThirdPartyNotices, AppDocument.Dependencies, AppDocument.Privacy],
            _navigation.Documents);
        Assert.Empty(_shell.Calls);
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_folder, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
