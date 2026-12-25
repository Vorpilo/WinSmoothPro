#if !STORE_EDITION
using System;
using System.ComponentModel;
using System.Diagnostics;
#endif

namespace WinSmoothPro.Services;

public static class AppRestart
{
    /// <summary>Starts a second copy as Administrator. Returns false if the user says no to the Windows question.</summary>
    public static bool TryStartAsAdministrator()
    {
#if STORE_EDITION
        return false;
#else
        if (Environment.ProcessPath is not string exePath)
        {
            return false;
        }

        try
        {
            using Process? started = Process.Start(new ProcessStartInfo(exePath) { UseShellExecute = true, Verb = "runas" });
            return started is not null;
        }
        catch (Win32Exception)
        {
            return false;
        }
#endif
    }
}
