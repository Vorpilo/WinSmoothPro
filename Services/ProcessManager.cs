using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace WinSmoothPro.Services;

public sealed record ProcessCloseReport(int Closed, IReadOnlyList<string> NotClosed);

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

        foreach (Process proc in Process.GetProcesses())
        {
            try
            {
                if (proc.Id <= 4 || proc.Id == selfPid)
                {
                    continue;
                }

                if (proc.SessionId == 0 || proc.SessionId != currentSession)
                {
                    continue;
                }

                if (ProtectedProcesses.Contains(proc.ProcessName))
                {
                    continue;
                }

                if (proc.MainWindowHandle == IntPtr.Zero)
                {
                    continue;
                }

                names.Add(proc.ProcessName);
            }
            catch
            {
                // Skip inaccessible or already-exited processes.
            }
            finally
            {
                proc.Dispose();
            }
        }

        return [.. names.OrderBy(n => n)];
    }

    public static Task<ProcessCloseReport> ShutdownUserAndBackgroundAppsAsync(CancellationToken cancellationToken = default)
    {
        return Task.Run(async () =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            int selfPid = Environment.ProcessId;
            int currentSession;
            using (var currentProcess = Process.GetCurrentProcess())
            {
                currentSession = currentProcess.SessionId;
            }

            var targets = new List<Process>();
            try
            {
                Process[] processes = Process.GetProcesses();
                for (int i = 0; i < processes.Length; i++)
                {
                    Process proc = processes[i];
                    if (cancellationToken.IsCancellationRequested)
                    {
                        for (int j = i; j < processes.Length; j++)
                        {
                            processes[j].Dispose();
                        }

                        cancellationToken.ThrowIfCancellationRequested();
                    }

                    try
                    {
                        if (proc.Id <= 4 || proc.Id == selfPid ||
                            proc.SessionId == 0 || proc.SessionId != currentSession ||
                            ProtectedProcesses.Contains(proc.ProcessName))
                        {
                            proc.Dispose();
                            continue;
                        }

                        // Only close visible user apps; leave windowless background processes alone.
                        if (proc.MainWindowHandle == IntPtr.Zero)
                        {
                            proc.Dispose();
                            continue;
                        }

                        proc.CloseMainWindow();
                        targets.Add(proc);
                    }
                    catch
                    {
                        proc.Dispose();
                    }
                }

                if (targets.Count > 0)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(1200), cancellationToken).ConfigureAwait(false);
                }

                int closed = 0;
                var notClosed = new List<string>();
                foreach (Process proc in targets)
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        if (proc.HasExited)
                        {
                            closed++;
                        }
                        else
                        {
                            notClosed.Add(proc.ProcessName);
                        }
                    }
                    catch
                    {
                        // Process exited or became inaccessible.
                    }
                }

                return new ProcessCloseReport(closed, notClosed);
            }
            finally
            {
                foreach (Process proc in targets)
                {
                    proc.Dispose();
                }
            }
        });
    }
}
