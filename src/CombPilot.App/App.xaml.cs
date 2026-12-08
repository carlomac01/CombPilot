// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.UI.Xaml;
using CombPilot.App.Services;
using CombPilot.Core;
using CombPilot.Core.Diagnostics;
using CombPilot.Core.Extraction;
using CombPilot.Core.Indexing;
using CombPilot.Core.Ocr;
using CombPilot.Core.Search;
using CombPilot.Core.Settings;
using CombPilot.Presentation.Services;
using CombPilot.Presentation.ViewModels;

namespace CombPilot.App;

/// <summary>Application entry point and composition root.</summary>
public partial class App : Application
{
    private ServiceProvider? _services;
    private ILogger? _logger;

    public App()
    {
#if DEVHOST
        // The DevHost flavour is started by dotnet.exe, a console program; detach so no console window lingers.
        DevHostNativeMethods.FreeConsole();
#endif

        // Resolve XAML and asset resources from this app's own PRI file, wherever the process was started from.
        // (By default an unpackaged app looks next to the host .exe, which is wrong when hosted by dotnet.exe.)
        ResourceManagerRequested += (_, e) =>
        {
            var pri = Path.Combine(AppContext.BaseDirectory, "CombPilot.pri");
            if (File.Exists(pri))
            {
                e.CustomResourceManager = new Microsoft.Windows.ApplicationModel.Resources.ResourceManager(pri);
            }
        };

        InitializeComponent();
        UnhandledException += OnXamlUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
    }

    public static new App Current => (App)Application.Current;

    public static T GetService<T>()
        where T : notnull => Current._services!.GetRequiredService<T>();

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _services = ConfigureServices();
        _logger = _services.GetRequiredService<ILoggerFactory>().CreateLogger("CombPilot");
        AppLog.Started(_logger, AppInfo.Version, Environment.OSVersion.VersionString);

        var window = _services.GetRequiredService<MainWindow>();
        _services.GetRequiredService<IThemeService>().Apply(_services.GetRequiredService<ISettingsStore>().Current.Theme);
        window.Activate();
    }

    private static ServiceProvider ConfigureServices()
    {
        var services = new ServiceCollection();
        var paths = new AppPaths();
        if (Environment.GetEnvironmentVariable(AppPaths.DataDirectoryVariable) is null)
        {
            LegacyDataMigration.Migrate(LegacyDataMigration.DefaultLegacyRoot, paths.Root);
        }

        services.AddSingleton(paths);
        services.AddLogging(builder =>
        {
            builder.SetMinimumLevel(LogLevel.Information);
            builder.AddProvider(new FileLoggerProvider(paths.LogsDirectory));
        });

        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<ISettingsStore, SettingsStore>();
        services.AddSingleton<IOcrService, WindowsOcrService>();
        services.AddSingleton<IExtractionService, ExtractionService>();
        services.AddSingleton<IDataProtector, WindowsDataProtector>();
        services.AddSingleton<IIndexStore, IndexStore>();
        services.AddSingleton<IIndexer, Indexer>();
        services.AddSingleton<ISearchEngine, SearchEngine>();

        services.AddSingleton<WindowContext>();
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<IShellService, ShellService>();
        services.AddSingleton<IClipboardService, ClipboardService>();
        services.AddSingleton<IThemeService, ThemeService>();
        services.AddSingleton<INavigationService, NavigationService>();

        services.AddSingleton<SearchViewModel>();
        services.AddSingleton<SettingsViewModel>();
        services.AddSingleton<AboutViewModel>();
        services.AddTransient<DocumentViewModel>();
        services.AddSingleton<MainWindow>();

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    private void OnXamlUnhandledException(object sender, Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
    {
        if (_logger is not null)
        {
            AppLog.UnhandledXaml(_logger, e.Exception, e.Message);
        }

        // Keep the app alive for recoverable UI errors; the user is told and the details are in the log.
        e.Handled = true;
        _services?.GetService<WindowContext>()?.ShowFatalError(e.Exception);
    }

    private void OnDomainUnhandledException(object sender, System.UnhandledExceptionEventArgs e)
    {
        if (_logger is not null && e.ExceptionObject is Exception ex)
        {
            AppLog.Unhandled(_logger, ex, "AppDomain");
        }
    }

    private void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        if (_logger is not null)
        {
            AppLog.Unhandled(_logger, e.Exception, "Task");
        }

        e.SetObserved();
    }
}

#if DEVHOST
internal static partial class DevHostNativeMethods
{
    [System.Runtime.InteropServices.LibraryImport("kernel32.dll")]
    [System.Runtime.InteropServices.DefaultDllImportSearchPaths(System.Runtime.InteropServices.DllImportSearchPath.System32)]
    [return: System.Runtime.InteropServices.MarshalAs(System.Runtime.InteropServices.UnmanagedType.Bool)]
    public static partial bool FreeConsole();
}
#endif

internal static partial class AppLog
{
    [LoggerMessage(1, LogLevel.Information, "CombPilot {Version} started on {OsVersion}")]
    public static partial void Started(ILogger logger, string version, string osVersion);

    [LoggerMessage(2, LogLevel.Critical, "Unhandled {Source} exception")]
    public static partial void Unhandled(ILogger logger, Exception exception, string source);

    [LoggerMessage(3, LogLevel.Critical, "Unhandled XAML exception: {Detail}")]
    public static partial void UnhandledXaml(ILogger logger, Exception exception, string detail);
}
