using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;

namespace WinSmoothPro.Services
{
    /// <summary>
    /// Safely identifies and closes non-essential user &amp; startup background apps
    /// in the current user session while strictly protecting all Windows OS services.
    /// </summary>
    public static class ProcessManager
    {
        private static readonly HashSet<string> ProtectedProcesses = new(StringComparer.OrdinalIgnoreCase)
        {
            "system", "idle", "registry", "smss", "csrss", "wininit", "winlogon",
            "services", "lsass", "svchost", "dwm", "explorer", "fontdrvhost",
            "sihost", "taskhostw", "ctfmon", "runtimebroker", "audiodg", "conhost",
            "dllhost", "searchindexer", "searchhost", "shellexperiencehost",
            "startmenuexperiencehost", "textinputhost", "securityhealthsystray",
            "securityhealthservice", "msmpeng", "nissrv", "wudfhost", "spoolsv",
            "lsaiso", "taskmgr", "applicationframehost", "systemsettings",
            "winsmoothpro", "dotnet", "devenv", "code"
        };

        public static List<string> GetRunningUserAppNames()
        {
            int selfPid = Environment.ProcessId;
            int currentSession;
            using (var currentProcess = Process.GetCurrentProcess())
            {
                currentSession = currentProcess.SessionId;
            }

            var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var proc in Process.GetProcesses())
            {
                try
                {
                    if (proc.Id <= 4 || proc.Id == selfPid) continue;
                    if (proc.SessionId == 0 || proc.SessionId != currentSession) continue;
                    if (ProtectedProcesses.Contains(proc.ProcessName)) continue;

                    names.Add(proc.ProcessName);
                }
                catch
                {
                    // Skip inaccessible processes
                }
                finally
                {
                    proc.Dispose();
                }
            }

            return names.OrderBy(n => n).ToList();
        }

        public static Task<int> ShutdownUserAndBackgroundAppsAsync()
        {
            return Task.Run(async () =>
            {
                int selfPid = Environment.ProcessId;
                int currentSession;
                using (var currentProcess = Process.GetCurrentProcess())
                {
                    currentSession = currentProcess.SessionId;
                }

                var targets = new List<Process>();

                foreach (var proc in Process.GetProcesses())
                {
                    try
                    {
                        if (proc.Id <= 4 || proc.Id == selfPid) { proc.Dispose(); continue; }
                        if (proc.SessionId == 0 || proc.SessionId != currentSession) { proc.Dispose(); continue; }
                        if (ProtectedProcesses.Contains(proc.ProcessName)) { proc.Dispose(); continue; }

                        // Step 1: Ask gracefully to close
                        if (proc.MainWindowHandle != IntPtr.Zero)
                        {
                            proc.CloseMainWindow();
                        }
                        targets.Add(proc);
                    }
                    catch
                    {
                        proc.Dispose();
                    }
                }

                if (targets.Count > 0)
                {
                    await Task.Delay(1200).ConfigureAwait(false);
                }

                int closed = 0;
                foreach (var proc in targets)
                {
                    try
                    {
                        if (proc.HasExited)
                        {
                            closed++;
                        }
                        else
                        {
                            proc.Kill(entireProcessTree: false);
                            closed++;
                        }
                    }
                    catch
                    {
                        // Already exited or protected by OS
                    }
                    finally
                    {
                        proc.Dispose();
                    }
                }

                return closed;
            });
        }
    }
}
