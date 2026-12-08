// Copyright (c) 2026 Carlo Cunanan.
// SPDX-License-Identifier: Apache-2.0

using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace CombPilot.Tests;

/// <summary>
/// Works around a graphics-driver fault in the test host. On Qualcomm Adreno devices (qcdx11arm64xum.dll), a process
/// without a window that has run Windows OCR concurrently and rendered a PDF page with Windows.Data.Pdf crashes with
/// an access violation while DLLs are unloaded at exit, after every test has finished and the results were written.
/// The app itself, which owns a window, exits cleanly (verified by the UI test ClosingNormally_ExitsCleanly).
/// When the test run is over, the process is ended with the runner's exit code, so failed tests still fail the
/// run, but driver teardown is skipped.
/// </summary>
internal static partial class ProcessExitGuard
{
    [ModuleInitializer]
    internal static void Install() =>
        AppDomain.CurrentDomain.ProcessExit += (_, _) =>
        {
            Console.Out.Flush();
            Console.Error.Flush();
            TerminateProcess(GetCurrentProcess(), (uint)Environment.ExitCode);
        };

    [LibraryImport("kernel32.dll")]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    private static partial nint GetCurrentProcess();

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool TerminateProcess(nint process, uint exitCode);
}
