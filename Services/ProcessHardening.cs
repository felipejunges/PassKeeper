using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace PassKeeper.Services;

/// <summary>Keeps the memory of this process out of crash dumps, as far as the system allows.</summary>
internal static partial class ProcessHardening
{
    private const int PrSetDumpable = 4;
    private const uint WerFaultReportingFlagNoHeap = 1;

    /// <summary>
    /// Call before the first secret is loaded, but not at startup: on Linux the desktop portal refuses
    /// hardened processes, and Avalonia asks it for the light or dark theme while starting.
    /// </summary>
    public static void Apply()
    {
        if (Debugger.IsAttached)
            return;

        // On Linux this also stops other programs of the same user from reading the memory.
        if (OperatingSystem.IsLinux())
            _ = SetProcessOption(PrSetDumpable, 0, 0, 0, 0);
        else if (OperatingSystem.IsWindows())
            _ = WerSetFlags(WerFaultReportingFlagNoHeap);
    }

    [LibraryImport("libc", EntryPoint = "prctl")]
    private static partial int SetProcessOption(int option, nuint arg2, nuint arg3, nuint arg4, nuint arg5);

    [LibraryImport("kernel32")]
    private static partial int WerSetFlags(uint flags);
}
