// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Windows.Automation;

namespace CombPilot.UiTests;

/// <summary>
/// End-to-end UI tests. Each test starts its own app instance with an isolated data folder and a generated folder of
/// sample documents (no real documents are used).
/// </summary>
[Collection("UI")]
public sealed class MainWindowTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "CombPilotUiTests", Guid.NewGuid().ToString("N")[..10]);

    public MainWindowTests()
    {
        Assert.SkipWhen(AppSession.FindApplication() is null, "Build the DevHost flavour first: build/Start-DevHost.ps1 -NoStart");
        Directory.CreateDirectory(_root);
    }

    private string DataDirectory => Path.Combine(_root, "data");

    private string DocumentsDirectory => Path.Combine(_root, "Sample Letters");

    public void Dispose()
    {
        try
        {
            Directory.Delete(_root, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }

    private void WriteSettings(object settings)
    {
        Directory.CreateDirectory(DataDirectory);
        File.WriteAllText(Path.Combine(DataDirectory, "settings.json"), JsonSerializer.Serialize(settings));
    }

    private void CreateSampleDocuments()
    {
        Directory.CreateDirectory(Path.Combine(DocumentsDirectory, "Q4"));
        File.WriteAllText(Path.Combine(DocumentsDirectory, "Phase 2 kickoff.txt"),
            "Hello everyone on the Phase 2 team,\r\nWe are pleased to confirm that the Phase 2\r\nReview will be held next Wednesday evening, 7 December, commencing at 5:00 pm.");
        File.WriteAllText(Path.Combine(DocumentsDirectory, "Plan approval.txt"), "Phase 1 plan approval form. Please return the form by Friday.");
        File.WriteAllText(Path.Combine(DocumentsDirectory, "Q4", "Newsletter.txt"),
            "Newsletter. Reminder: the Phase 2 Review meeting notes are attached. Slides for the Phase 2 review are on the shared drive.");
        File.WriteAllBytes(Path.Combine(DocumentsDirectory, "Office hours.docx"), Docx("The office is open on Tuesdays from 8:30 am."));
        File.WriteAllBytes(Path.Combine(DocumentsDirectory, "Damaged.docx"), "not a document"u8.ToArray());
    }

    private static byte[] Docx(string text)
    {
        using var buffer = new MemoryStream();
        using (var archive = new ZipArchive(buffer, ZipArchiveMode.Create, leaveOpen: true))
        {
            using var writer = new StreamWriter(archive.CreateEntry("word/document.xml").Open(), new UTF8Encoding(false));
            writer.Write("<?xml version=\"1.0\"?><w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\"><w:body><w:p><w:r><w:t>"
                + text + "</w:t></w:r></w:p></w:body></w:document>");
        }

        return buffer.ToArray();
    }

    private AppSession StartWithSamples(string theme = "System")
    {
        CreateSampleDocuments();
        WriteSettings(new { Folder = DocumentsDirectory, Theme = theme, UseOcr = true, UpdateIndexOnStart = true, IncludeSubfolders = true });
        return AppSession.Start(DataDirectory, "IndexFolderButton");
    }

    private static void IndexAndWait(AppSession app)
    {
        app.Invoke("IndexFolderButton");
        Assert.True(AppSession.WaitUntil(() => app.IsVisible("UpdateIndexButton"), TimeSpan.FromSeconds(60)), "Indexing did not finish.");
    }

    private static void Search(AppSession app, string text)
    {
        app.SetText("QueryBox", text);
        app.Invoke("SearchButton");
        Thread.Sleep(800);
    }

    [Fact]
    public void FirstRun_AsksForAFolder()
    {
        using var app = AppSession.Start(DataDirectory, "ChooseFolderPromptButton");

        Assert.Equal("CombPilot", app.Window.Current.Name);
        Assert.Equal("No folder selected", app.GetText("FolderName"));
        Assert.True(app.IsVisible("ChooseFolderPromptButton"));
        Assert.False(app.Find("QueryBox").Current.IsEnabled);
        app.Screenshot("01-first-run");
    }

    [Fact]
    public void IndexAndSearch_FindsThePhraseAcrossLineBreaks()
    {
        using var app = StartWithSamples();
        Assert.Equal("Sample Letters", app.GetText("FolderName"));
        app.Screenshot("02-index-prompt");

        IndexAndWait(app);
        Assert.Contains("5 documents", app.GetAllText("IndexSummary"), StringComparison.Ordinal);
        Assert.True(app.IsVisible("NotSearchableLink"), "The damaged document should be reported.");
        Assert.True(app.IsVisible("WelcomeTitle"));

        Search(app, "Phase 2 Review");

        Assert.True(AppSession.WaitUntil(() => app.IsVisible("ResultsList")));
        Assert.Equal(2, app.CountListItems("ResultsList"));
        Assert.StartsWith("2 documents · 3 matches", app.GetText("ResultsSummary"), StringComparison.Ordinal);
        Assert.Equal("Newsletter.txt", app.GetText("DetailFileName"));
        var firstItem = app.Find("ResultsList").FindFirst(System.Windows.Automation.TreeScope.Children,
            new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.ControlTypeProperty, System.Windows.Automation.ControlType.ListItem));
        Assert.Equal("Newsletter.txt, 2 matches, Text", firstItem.Current.Name);
        var cleared = AppSession.WaitUntil(() => !app.IsVisible("StatusInfoBar"), TimeSpan.FromSeconds(3));
        if (!cleared)
        {
            app.Screenshot("debug-status");
        }

        Assert.True(cleared, "The 'Index updated' message should be cleared by a search. Visible: " + (cleared ? string.Empty : app.GetAllText("StatusInfoBar")));
        app.Screenshot("03-results");

        app.SelectListItem("ResultsList", 1);
        Assert.True(AppSession.WaitUntil(() => app.GetText("DetailFileName") == "Phase 2 kickoff.txt"));
        app.Screenshot("04-second-result");
    }

    [Fact]
    public void Search_WithNoMatches_ShowsGuidance()
    {
        using var app = StartWithSamples();
        IndexAndWait(app);

        Search(app, "excursion to the zoo");

        Assert.True(AppSession.WaitUntil(() => app.IsVisible("NoResultsTitle")));
        Assert.False(app.IsVisible("ResultsList"));
        app.Screenshot("05-no-results");
    }

    [Fact]
    public void Options_ChangeWhatMatches()
    {
        using var app = StartWithSamples();
        IndexAndWait(app);

        app.Toggle("MatchCaseCheckBox");
        Search(app, "Phase 2 Review");
        Assert.True(AppSession.WaitUntil(() => app.IsVisible("ResultsList")));
        Assert.StartsWith("2 documents · 2 matches", app.GetText("ResultsSummary"), StringComparison.Ordinal);
    }

    [Fact]
    public void NotSearchableFiles_AreListed()
    {
        using var app = StartWithSamples();
        IndexAndWait(app);

        app.Invoke("NotSearchableLink");
        var list = app.Find("ListDialogItems");
        Assert.Contains("Damaged.docx", list.FindAll(System.Windows.Automation.TreeScope.Descendants, System.Windows.Automation.Condition.TrueCondition)
            .Cast<System.Windows.Automation.AutomationElement>().Select(e => e.Current.Name).FirstOrDefault(n => n.Contains("Damaged", StringComparison.Ordinal)) ?? string.Empty,
            StringComparison.Ordinal);
        app.Screenshot("06-not-searchable");
    }

    [Fact]
    public void IndexIsKept_AndReusedOnNextStart()
    {
        using (var app = StartWithSamples())
        {
            IndexAndWait(app);
        }

        using var again = AppSession.Start(DataDirectory, "UpdateIndexButton");
        Assert.True(AppSession.WaitUntil(() => again.GetAllText("IndexSummary").Contains("5 documents", StringComparison.Ordinal)));
        Assert.False(again.IsVisible("IndexFolderButton"));
        Assert.Single(Directory.GetFiles(Path.Combine(DataDirectory, "Index"), "*.cpidx"));
    }

    [Fact]
    public void DarkTheme_AndNarrowLayout_Render()
    {
        using var app = StartWithSamples(theme: "Dark");
        IndexAndWait(app);
        Search(app, "Phase 2 Review");
        Assert.True(AppSession.WaitUntil(() => app.IsVisible("ResultsList")));
        app.Screenshot("07-results-dark");

        app.Resize(760, 900);
        Assert.True(app.IsVisible("DetailFileName"));
        app.Screenshot("08-narrow-dark");
    }

    /// <summary>
    /// Opt-in check against a real folder (COMBPILOT_UI_REAL_FOLDER and COMBPILOT_UI_REAL_PHRASE). The index lives in the
    /// test's temporary data folder and is deleted afterwards. Screenshots may show document text: they are written
    /// to artifacts/ (git-ignored) and should be deleted after review.
    /// </summary>
    [Fact]
    public void RealFolder_IndexAndSearch()
    {
        var folder = Environment.GetEnvironmentVariable("COMBPILOT_UI_REAL_FOLDER");
        var phrase = Environment.GetEnvironmentVariable("COMBPILOT_UI_REAL_PHRASE");
        Assert.SkipWhen(string.IsNullOrEmpty(folder) || string.IsNullOrEmpty(phrase), "Set COMBPILOT_UI_REAL_FOLDER and COMBPILOT_UI_REAL_PHRASE to run.");

        WriteSettings(new { Folder = folder, Theme = "System", UseOcr = true, UpdateIndexOnStart = true, IncludeSubfolders = true });
        using var app = AppSession.Start(DataDirectory, "IndexFolderButton");
        app.Invoke("IndexFolderButton");
        Thread.Sleep(1500);
        app.Screenshot("real-01-indexing");
        Assert.True(AppSession.WaitUntil(() => app.IsVisible("UpdateIndexButton"), TimeSpan.FromMinutes(10)), "Indexing did not finish.");

        Search(app, phrase!);
        Assert.True(AppSession.WaitUntil(() => app.IsVisible("ResultsList")));
        TestContext.Current.SendDiagnosticMessage($"{app.GetAllText("IndexSummary")} | {app.GetText("ResultsSummary")} | first: {app.GetText("DetailFileName")}");
        app.Screenshot("real-02-results");

        // Closing normally after OCR must not crash (checks for graphics-driver problems at process exit).
        Assert.Equal(0, app.CloseGracefully(TimeSpan.FromSeconds(30)));
    }

    [Fact]
    public void ClosingNormally_ExitsCleanly()
    {
        using var app = StartWithSamples();
        IndexAndWait(app);
        Search(app, "Phase 2 Review");
        Assert.Equal(0, app.CloseGracefully(TimeSpan.FromSeconds(30)));
    }

    [Fact]
    public void SettingsAndAbout_Open()
    {
        using var app = StartWithSamples();

        app.Navigate("Settings");
        Assert.True(app.IsVisible("OcrToggle"));
        Assert.Contains("text recognition", app.GetText("OcrStatus"), StringComparison.OrdinalIgnoreCase);
        app.Screenshot("09-settings");

        app.Navigate("About");
        Assert.Contains("Version", app.GetAllText("AboutVersion"), StringComparison.Ordinal);
        app.Screenshot("10-about");
    }

    [Fact]
    public void About_ShowsFormattedDocumentsInApp()
    {
        using var app = StartWithSamples();
        app.Navigate("About");

        // Markdown document: real headings (with heading levels for screen readers) and a rendered table.
        app.Invoke("AboutNoticesButton");
        var heading = app.FindByName("Third-party notices", ControlType.Text);
        Assert.NotEqual(AutomationHeadingLevel.None, (AutomationHeadingLevel)heading.GetCurrentPropertyValue(AutomationElement.HeadingLevelProperty));
        Assert.NotNull(app.FindByName("Component", ControlType.Text));
        Assert.DoesNotContain(
            app.Window.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text)).Cast<AutomationElement>(),
            e => e.Current.Name.StartsWith("## ", StringComparison.Ordinal) || e.Current.Name.StartsWith("| ", StringComparison.Ordinal));
        app.Screenshot("11-document-notices");

        app.Invoke("DocumentBackButton");
        app.Invoke("AboutLicenceButton");
        Assert.True(AppSession.WaitUntil(() => app.Window.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.NameProperty, "Licence")) is not null));
        app.Screenshot("12-document-licence");

        app.Invoke("DocumentBackButton");
        app.Invoke("AboutPrivacyButton");
        Assert.NotNull(app.FindByName("Privacy statement", ControlType.Text));
        app.Screenshot("13-document-privacy");
    }

    /// <summary>
    /// In a wide window, Settings and About are centred at the same position and each document row keeps its full
    /// title in a narrow window. Guards against the ScrollViewer centring glitch and clipped buttons.
    /// </summary>
    [Fact]
    public void Pages_AreCentredAndDocumentRowsFitAtAnyWidth()
    {
        using var app = StartWithSamples();
        app.Resize(1480, 840);

        var lefts = new Dictionary<string, double>();
        foreach (var (navigation, title) in new[] { ("Settings", "Settings"), ("About", "About") })
        {
            app.Navigate(navigation);
            var heading = app.Window.FindAll(TreeScope.Descendants, new AndCondition(
                    new PropertyCondition(AutomationElement.NameProperty, title),
                    new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text)))
                .Cast<AutomationElement>()
                .First(e => (AutomationHeadingLevel)e.GetCurrentPropertyValue(AutomationElement.HeadingLevelProperty) == AutomationHeadingLevel.Level1);
            lefts[navigation] = heading.Current.BoundingRectangle.Left;
        }

        app.Screenshot("14-about-wide");
        Assert.True(Math.Abs(lefts["Settings"] - lefts["About"]) <= 4, $"Titles not aligned: Settings={lefts["Settings"]:N0}, About={lefts["About"]:N0}");

        app.Resize(640, 820);
        foreach (var title in new[] { "Licence", "Notice", "Third-party notices", "Dependencies", "Privacy statement" })
        {
            var text = app.FindByName(title, ControlType.Text);
            var row = TreeWalker.ControlViewWalker.GetParent(text);
            while (row is not null && row.Current.ControlType != ControlType.Button)
            {
                row = TreeWalker.ControlViewWalker.GetParent(row);
            }

            Assert.NotNull(row);
            AppSession.ScrollIntoView(row!);
            Assert.True(row!.Current.BoundingRectangle.Width > 400, $"Row '{title}' is too narrow: {row.Current.BoundingRectangle}, offscreen={row.Current.IsOffscreen}, window={app.Window.Current.BoundingRectangle}.");
        }

        app.Screenshot("15-about-narrow");
    }
}
