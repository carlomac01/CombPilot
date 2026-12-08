// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using CombPilot.Core;

namespace CombPilot.UiTests;

/// <summary>Starts CombPilot (DevHost build) with an isolated data folder and exposes UI Automation helpers.</summary>
internal sealed partial class AppSession : IDisposable
{
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromSeconds(20);
    private readonly Process _process;

    private AppSession(Process process, AutomationElement window)
    {
        _process = process;
        Window = window;
    }

    public AutomationElement Window { get; }

    public static string RepositoryRoot
    {
        get
        {
            var directory = new DirectoryInfo(AppContext.BaseDirectory);
            while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Directory.Build.props")))
            {
                directory = directory.Parent;
            }

            return directory?.FullName ?? throw new InvalidOperationException("Repository root not found.");
        }
    }

    public static string ScreenshotDirectory => Path.Combine(RepositoryRoot, "artifacts", "ui-screenshots");

    /// <summary>The DevHost build of the app, or null when it has not been built.</summary>
    public static string? FindApplication()
    {
        var bin = Path.Combine(RepositoryRoot, "artifacts", "devhost", "CombPilot.App", "bin");
        return Directory.Exists(bin)
            ? Directory.EnumerateFiles(bin, "CombPilot.dll", SearchOption.AllDirectories).FirstOrDefault()
            : null;
    }

    public static AppSession Start(string dataDirectory, string readyAutomationId)
    {
        var app = FindApplication() ?? throw new InvalidOperationException("Build the DevHost flavour first (build/Start-DevHost.ps1 -NoStart).");
        var appDirectory = Path.GetDirectoryName(app)!;
        var info = new ProcessStartInfo("dotnet")
        {
            UseShellExecute = false,
            WorkingDirectory = appDirectory,
        };
        info.ArgumentList.Add("exec");
        info.ArgumentList.Add(app);
        info.Environment[AppPaths.DataDirectoryVariable] = dataDirectory;
        info.Environment["MICROSOFT_WINDOWSAPPRUNTIME_BASE_DIRECTORY"] = appDirectory + Path.DirectorySeparatorChar;

        var process = Process.Start(info) ?? throw new InvalidOperationException("Could not start the app.");
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(45);
        while (DateTime.UtcNow < deadline)
        {
            if (process.HasExited)
            {
                throw new InvalidOperationException($"The app exited during start-up with code 0x{process.ExitCode:X8}.");
            }

            var window = AutomationElement.RootElement.FindFirst(TreeScope.Children, new AndCondition(
                new PropertyCondition(AutomationElement.ProcessIdProperty, process.Id),
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Window)));
            if (window is not null && window.Current.Name == "CombPilot" && window.FindFirst(TreeScope.Descendants, ById(readyAutomationId)) is not null)
            {
                Thread.Sleep(1200);
                return new AppSession(process, window);
            }

            Thread.Sleep(250);
        }

        process.Kill(true);
        throw new TimeoutException("The main window did not appear.");
    }

    public static PropertyCondition ById(string automationId) => new(AutomationElement.AutomationIdProperty, automationId);

    public AutomationElement Find(string automationId, TimeSpan? timeout = null) =>
        WaitFor(() => Window.FindFirst(TreeScope.Descendants, ById(automationId)), timeout)
        ?? throw new InvalidOperationException($"Element '{automationId}' was not found.");

    public AutomationElement? TryFind(string automationId) => Window.FindFirst(TreeScope.Descendants, ById(automationId));

    public AutomationElement FindByName(string name, ControlType type, TimeSpan? timeout = null) =>
        WaitFor(() => Window.FindFirst(TreeScope.Descendants, new AndCondition(
            new PropertyCondition(AutomationElement.NameProperty, name),
            new PropertyCondition(AutomationElement.ControlTypeProperty, type))), timeout)
        ?? throw new InvalidOperationException($"{type.ProgrammaticName} '{name}' was not found.");

    public static T? WaitFor<T>(Func<T?> probe, TimeSpan? timeout = null)
        where T : class
    {
        var deadline = DateTime.UtcNow + (timeout ?? DefaultTimeout);
        while (true)
        {
            var value = probe();
            if (value is not null || DateTime.UtcNow > deadline)
            {
                return value;
            }

            Thread.Sleep(150);
        }
    }

    public static bool WaitUntil(Func<bool> condition, TimeSpan? timeout = null) =>
        WaitFor(() => condition() ? new object() : null, timeout) is not null;

    public void Invoke(string automationId) => ((InvokePattern)Find(automationId).GetCurrentPattern(InvokePattern.Pattern)).Invoke();

    /// <summary>Types into a text box, or into the text box inside a composite control such as AutoSuggestBox.</summary>
    public void SetText(string automationId, string text)
    {
        var element = Find(automationId);
        if (!element.TryGetCurrentPattern(ValuePattern.Pattern, out var pattern))
        {
            element = element.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Edit))
                ?? throw new InvalidOperationException($"No text box inside '{automationId}'.");
            pattern = element.GetCurrentPattern(ValuePattern.Pattern);
        }

        ((ValuePattern)pattern).SetValue(text);
        Thread.Sleep(200);
    }

    public string GetText(string automationId) => Find(automationId).Current.Name;

    /// <summary>Concatenated names of an element and its text descendants (for composite text blocks).</summary>
    public string GetAllText(string automationId)
    {
        var element = Find(automationId);
        var texts = element.FindAll(TreeScope.Subtree, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Text))
            .Cast<AutomationElement>()
            .Select(e => e.Current.Name);
        return string.Join(" ", texts.Prepend(element.Current.Name));
    }

    public void Toggle(string automationId) =>
        ((TogglePattern)Find(automationId).GetCurrentPattern(TogglePattern.Pattern)).Toggle();

    public void SelectListItem(string automationId, int index)
    {
        var list = Find(automationId);
        var items = list.FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem));
        ((SelectionItemPattern)items[index].GetCurrentPattern(SelectionItemPattern.Pattern)).Select();
        Thread.Sleep(300);
    }

    public int CountListItems(string automationId) =>
        Find(automationId).FindAll(TreeScope.Children, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.ListItem)).Count;

    public void Navigate(string name)
    {
        var item = FindByName(name, ControlType.ListItem);
        ((SelectionItemPattern)item.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();
        Thread.Sleep(700);
    }

    /// <summary>Collapsed XAML elements are removed from the automation tree, so presence means visible.</summary>
    public bool IsVisible(string automationId) => TryFind(automationId) is not null;

    /// <summary>
    /// Scrolls the nearest scrollable ancestor until the element is on screen. Off-screen elements report an empty
    /// bounding rectangle, so measure only after calling this (small or high-DPI screens show less of a page).
    /// </summary>
    public static void ScrollIntoView(AutomationElement element)
    {
        var scroller = TreeWalker.ControlViewWalker.GetParent(element);
        while (scroller is not null && !(bool)scroller.GetCurrentPropertyValue(AutomationElement.IsScrollPatternAvailableProperty))
        {
            scroller = TreeWalker.ControlViewWalker.GetParent(scroller);
        }

        if (scroller is null)
        {
            return;
        }

        var scroll = (ScrollPattern)scroller.GetCurrentPattern(ScrollPattern.Pattern);
        if (element.Current.IsOffscreen && scroll.Current.VerticallyScrollable)
        {
            scroll.SetScrollPercent(ScrollPattern.NoScroll, 0);
            for (var i = 0; i < 20 && element.Current.IsOffscreen && scroll.Current.VerticalScrollPercent < 100; i++)
            {
                scroll.ScrollVertical(ScrollAmount.SmallIncrement);
                Thread.Sleep(50);
            }

            Thread.Sleep(200);
        }
    }

    public void Resize(int width, int height)
    {
        var handle = new IntPtr(Window.Current.NativeWindowHandle);
        SetWindowPos(handle, IntPtr.Zero, 40, 40, width, height, 0x0004 | 0x0010);
        Thread.Sleep(900);
    }

    /// <summary>Saves a screenshot of the window for review.</summary>
    public string Screenshot(string name)
    {
        Thread.Sleep(700);
        Directory.CreateDirectory(ScreenshotDirectory);
        var path = Path.Combine(ScreenshotDirectory, name + ".png");
        var handle = new IntPtr(Window.Current.NativeWindowHandle);
        GetWindowRect(handle, out var rect);
        using var bitmap = new Bitmap(rect.Right - rect.Left, rect.Bottom - rect.Top);
        using (var graphics = Graphics.FromImage(bitmap))
        {
            var hdc = graphics.GetHdc();
            PrintWindow(handle, hdc, 2);
            graphics.ReleaseHdc(hdc);
        }

        bitmap.Save(path, ImageFormat.Png);
        return path;
    }

    /// <summary>Closes the window as a user would and returns the process exit code.</summary>
    public int CloseGracefully(TimeSpan timeout)
    {
        ((WindowPattern)Window.GetCurrentPattern(WindowPattern.Pattern)).Close();
        if (!_process.WaitForExit((int)timeout.TotalMilliseconds))
        {
            throw new TimeoutException("The app did not exit after its window was closed.");
        }

        return _process.ExitCode;
    }

    public void Dispose()
    {
        try
        {
            if (!_process.HasExited)
            {
                _process.Kill(true);
                _process.WaitForExit(5000);
            }
        }
        catch (InvalidOperationException)
        {
        }

        _process.Dispose();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GetWindowRect(IntPtr hWnd, out Rect rect);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool PrintWindow(IntPtr hWnd, IntPtr hdc, uint flags);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool SetWindowPos(IntPtr hWnd, IntPtr insertAfter, int x, int y, int cx, int cy, uint flags);
}
