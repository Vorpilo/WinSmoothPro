using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32.SafeHandles;

namespace WinSmoothPro.Services;

public sealed record ProcessCloseReport(IReadOnlyList<string> Closed, IReadOnlyList<string> NotClosed);

public sealed record UserAppList(IReadOnlyList<string> Open, IReadOnlyList<string> Background);

/// <summary>Closes the apps a user started. Windows, security, driver and accessibility programs are left alone.</summary>
public static partial class ProcessManager
{
    private const uint QueryLimitedInformation = 0x1000;
    private const string FolderWindowClass = "CabinetWClass";
    private const string StoreAppWindowClass = "ApplicationFrameWindow";
    private const string UsersFolder = @":\Users\";

    private static readonly TimeSpan WindowTimeout = TimeSpan.FromSeconds(8);
    private static readonly TimeSpan ExitTimeout = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan PollInterval = TimeSpan.FromMilliseconds(250);

    private static readonly HashSet<string> ProtectedProcesses = new(StringComparer.OrdinalIgnoreCase)
    {
        "system", "idle", "registry", "smss", "csrss", "wininit", "winlogon",
        "services", "lsass", "svchost", "dwm", "explorer", "fontdrvhost",
        "sihost", "taskhostw", "ctfmon", "runtimebroker", "audiodg", "conhost", "openconsole",
        "dllhost", "searchindexer", "searchhost", "shellexperiencehost", "shellhost",
        "startmenuexperiencehost", "textinputhost", "securityhealthsystray",
        "securityhealthservice", "msmpeng", "nissrv", "wudfhost", "spoolsv",
        "lsaiso", "taskmgr", "applicationframehost", "systemsettings", "lockapp",

        // Part of Windows, or ends together with the app that uses it.
        "onedrive", "msedgewebview2", "widgetservice", "microsoftstartfeedprovider",

        // Lenovo's on-screen display for the volume, brightness and Fn keys.
        "tposd",

        // Screen readers and other accessibility tools.
        "narrator", "magnify", "osk", "nvda", "jfw",

        // Stopping a virtual machine this way is like pulling its power cable.
        "vmware-vmx", "vboxheadless", "vboxsvc"
    };

    // Security, driver, hardware and VPN software, matched by its install folder.
    private static readonly string[] ProtectedFolders =
    [
        @"\WindowsApps\MicrosoftWindows.", @"\WindowsApps\Microsoft.SecHealthUI", @"\Windows\System32\DriverStore\",
        @"\Microsoft\OneDrive\", @"\Microsoft OneDrive\", @"\Microsoft Shared\ink\",
        @"\Windows Defender", @"\ESET\", @"\Avast Software\", @"\AVG\", @"\Avira\", @"\Kaspersky Lab\",
        @"\Malwarebytes\", @"\Bitdefender", @"\McAfee", @"\Norton", @"\Symantec\", @"\Sophos\", @"\Trend Micro\", @"\F-Secure\",
        @"\NVIDIA Corporation\", @"\AMD\", @"\Intel\", @"\Realtek\", @"\Synaptics\", @"\Elantech\", @"\Dolby\",
        @"\Logitech\", @"\LogiOptionsPlus\", @"\Lenovo\", @"\Dell\", @"\HP\", @"\Hewlett-Packard\", @"\ASUS\", @"\Acer\", @"\MSI\",
        @"\Waves\", @"\Razer\", @"\Corsair\", @"\SteelSeries\", @"\Tablet\", @"\Microsoft Mouse and Keyboard Center\",
        @"\WireGuard\", @"\OpenVPN", @"\NordVPN\", @"\ProtonVPN\", @"\Proton\VPN\", @"\Cloudflare\", @"\Tailscale\", @"\Mullvad VPN\", @"\ExpressVPN\", @"\Surfshark\"
    ];

    private static readonly string[] InstallerNames = ["setup", "install", "unins"];

    private readonly record struct AppProcess(int Id, string Name, bool HasWindow);

    private sealed record Snapshot(List<AppProcess> Processes, List<AppWindow> Windows, UserAppList Apps);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial SafeProcessHandle OpenProcess(uint access, [MarshalAs(UnmanagedType.Bool)] bool inherit, int processId);

    [LibraryImport("kernel32.dll", EntryPoint = "QueryFullProcessImageNameW", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static unsafe partial bool QueryFullProcessImageName(SafeProcessHandle process, uint flags, char* path, ref uint length);

    public static UserAppList GetUserApps() => TakeSnapshot().Apps;

    public static bool IsInstallerRunning()
    {
        bool running = false;
        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    running |= process.ProcessName.Equals("msiexec", StringComparison.OrdinalIgnoreCase) ||
                        InstallerNames.Any(part => process.ProcessName.Contains(part, StringComparison.OrdinalIgnoreCase));
                }
                catch (InvalidOperationException)
                {
                    // The process has already exited.
                }
            }
        }

        return running;
    }

    /// <summary>Decides whether a process belongs to an app the user started.</summary>
    public static bool IsUserApp(string name, string? path, bool hasWindow, string windowsFolder)
    {
        if (ProtectedProcesses.Contains(name) ||
            name.StartsWith("WinSmooth", StringComparison.OrdinalIgnoreCase) ||
            InstallerNames.Any(part => name.Contains(part, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        if (path is null)
        {
            return hasWindow;
        }

        string location = WithoutAccountName(path);
        if (ProtectedFolders.Any(folder => location.Contains(folder, StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        // Tools inside the Windows folder count only while the user has them open, such as Notepad.
        return hasWindow || !path.StartsWith(windowsFolder.TrimEnd('\\') + '\\', StringComparison.OrdinalIgnoreCase);
    }

    // A Windows account can be called "HP" or "Dell", which must not be taken for an install folder.
    private static string WithoutAccountName(string path)
    {
        if (path.IndexOf(UsersFolder, StringComparison.OrdinalIgnoreCase) != 1)
        {
            return path;
        }

        int end = path.IndexOf('\\', 1 + UsersFolder.Length);
        return end < 0 ? path : path[end..];
    }

    /// <summary>
    /// Returns only the app name from a Store app title such as "Inbox - Mail". The rest can be private,
    /// such as a file name or an e-mail address, and does not belong in the log.
    /// </summary>
    public static string GetStoreAppName(string title)
    {
        int split = title.LastIndexOf("- ", StringComparison.Ordinal);
        string name = (split < 0 ? title : title[(split + 2)..]).Trim(' ', '\u200E');
        return name.Length == 0 ? "Store app" : name;
    }

    /// <summary>
    /// Asks every open app to close, then stops what is still running in the background. If apps keep a window
    /// open, <paramref name="confirmForceClose"/> decides: true stops them, false cancels the whole cleanup.
    /// </summary>
    public static Task<ProcessCloseReport> CloseUserAppsAsync(
        Func<IReadOnlyList<string>, Task<bool>>? confirmForceClose = null,
        CancellationToken cancellationToken = default)
    {
        return Task.Run(async () =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            Snapshot before = TakeSnapshot();
            string[] requested = [.. before.Apps.Open, .. before.Apps.Background];

            before.Windows.ForEach(AppWindows.RequestClose);
            await WaitUntilAsync(() => TakeSnapshot().Windows.Count == 0, WindowTimeout, cancellationToken).ConfigureAwait(false);

            bool force = false;
            IReadOnlyList<string> stillOpen = TakeSnapshot().Apps.Open;
            if (stillOpen.Count > 0 && confirmForceClose is not null)
            {
                force = await confirmForceClose(stillOpen).ConfigureAwait(false);
                if (!force)
                {
                    throw new OperationCanceledException("Cleanup was cancelled because apps are still open.");
                }
            }

            // Apps may still be saving after their window closes, so give them time to exit by themselves.
            HashSet<int> closing = [.. before.Processes.Where(app => app.HasWindow).Select(app => app.Id)];
            await WaitUntilAsync(
                () => !TakeSnapshot().Processes.Any(app => !app.HasWindow && closing.Contains(app.Id)),
                ExitTimeout,
                cancellationToken).ConfigureAwait(false);

            // Two passes, because some apps start a helper again when they are stopped.
            for (int pass = 0; pass < 2; pass++)
            {
                cancellationToken.ThrowIfCancellationRequested();
                List<AppProcess> targets = [.. TakeSnapshot().Processes.Where(app => force || !app.HasWindow)];
                if (targets.Count == 0)
                {
                    break;
                }

                targets.ForEach(Stop);
                await Task.Delay(TimeSpan.FromMilliseconds(700), cancellationToken).ConfigureAwait(false);
            }

            UserAppList after = TakeSnapshot().Apps;
            var running = new HashSet<string>([.. after.Open, .. after.Background], StringComparer.OrdinalIgnoreCase);
            return new ProcessCloseReport(
                [.. requested.Where(name => !running.Contains(name))],
                [.. running.Order(StringComparer.OrdinalIgnoreCase)]);
        });
    }

    private static async Task WaitUntilAsync(Func<bool> isDone, TimeSpan timeout, CancellationToken cancellationToken)
    {
        var timer = Stopwatch.StartNew();
        while (!isDone() && timer.Elapsed < timeout)
        {
            await Task.Delay(PollInterval, cancellationToken).ConfigureAwait(false);
        }
    }

    private static Snapshot TakeSnapshot()
    {
        List<AppWindow> windows = AppWindows.GetOpen();
        HashSet<int> withWindow = [.. windows.Select(window => window.ProcessId)];
        string windowsFolder = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        int currentSession;
        using (var currentProcess = Process.GetCurrentProcess())
        {
            currentSession = currentProcess.SessionId;
        }

        var apps = new List<AppProcess>();
        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    bool hasWindow = withWindow.Contains(process.Id);
                    if (process.Id > 4 && process.Id != Environment.ProcessId &&
                        process.SessionId != 0 && process.SessionId == currentSession &&
                        IsUserApp(process.ProcessName, GetPath(process.Id), hasWindow, windowsFolder))
                    {
                        apps.Add(new AppProcess(process.Id, process.ProcessName, hasWindow));
                    }
                }
                catch (Exception ex) when (ex is Win32Exception or InvalidOperationException)
                {
                    // The process has already exited.
                }
            }
        }

        // Folder windows belong to explorer.exe, which also runs the desktop and taskbar. Store app windows
        // belong to a shared Windows host. Only these windows are closed; both processes keep running.
        HashSet<int> appIds = [.. apps.Select(app => app.Id)];
        List<AppWindow> closable =
        [
            .. windows.Where(window => appIds.Contains(window.ProcessId) ||
                window.ClassName == FolderWindowClass ||
                (window.ClassName == StoreAppWindowClass && !window.IsCloaked))
        ];

        var open = new SortedSet<string>(apps.Where(app => app.HasWindow).Select(app => app.Name), StringComparer.OrdinalIgnoreCase);
        foreach (AppWindow window in closable.Where(window => !appIds.Contains(window.ProcessId)))
        {
            open.Add(window.ClassName == FolderWindowClass ? "File Explorer" : GetStoreAppName(window.Title));
        }

        var background = new SortedSet<string>(apps.Select(app => app.Name), StringComparer.OrdinalIgnoreCase);
        background.ExceptWith(open);
        return new Snapshot(apps, closable, new UserAppList([.. open], [.. background]));
    }

    private static void Stop(AppProcess app)
    {
        try
        {
            using Process process = Process.GetProcessById(app.Id);
            if (process.ProcessName == app.Name)
            {
                process.Kill();
            }
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or ArgumentException)
        {
            // Already closed, or running as Administrator. The final check reports what is still running.
        }
    }

    private static unsafe string? GetPath(int processId)
    {
        using SafeProcessHandle handle = OpenProcess(QueryLimitedInformation, false, processId);
        if (handle.IsInvalid)
        {
            return null;
        }

        char[] buffer = new char[1024];
        uint length = (uint)buffer.Length;
        fixed (char* path = buffer)
        {
            return QueryFullProcessImageName(handle, 0, path, ref length) ? new string(path, 0, (int)length) : null;
        }
    }
}
