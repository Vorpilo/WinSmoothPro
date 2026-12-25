using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Win32;

namespace WinSmoothPro.Services;

public sealed class BrowserProfileInfo
{
    public string Name { get; set; } = string.Empty;
    public string BasePath { get; set; } = string.Empty;
    public bool IsFirefox { get; set; }
    public bool Enabled { get; set; } = true;
}

public sealed record CleanupOptions(
    bool KillBackgroundApps,
    bool CleanNormalTemp,
    bool CleanBrowsers,
    bool CleanDetailedSystem,
    bool CleanShaderAndThumbnails,
    bool FlushDns,
    bool EmptyRecycleBin,
    bool RunStandbyMemoryCleaner,
    bool QuickRamTrimOnly,
    List<BrowserProfileInfo> Browsers,
    bool CleanProtectedCaches = false,
    bool CleanAppCaches = false);

public sealed record ScanReport(
    long NormalTempBytes,
    long BrowserCacheBytes,
    long DetailedSystemBytes,
    long ShaderThumbBytes,
    List<string> RunningUserApps,
    long AppCacheBytes = 0)
{
    public long TotalBytes => NormalTempBytes + BrowserCacheBytes + DetailedSystemBytes + ShaderThumbBytes + AppCacheBytes;
}

public sealed record CleanReport(
    long TotalBytesFreed,
    int FilesDeleted,
    int FilesSkipped,
    int AppsClosed,
    IReadOnlyList<string> AppsNotClosed,
    IReadOnlyList<SkippedCleanupItem> SkippedItems,
    bool DnsFlushed,
    int DnsAttempts,
    bool RecycleBinEmptied,
    MemoryCleanResult? MemoryResult,
    long EstimatedBytes,
    TimeSpan Duration,
    IReadOnlyList<CleanupOperationResult> Operations);

public sealed record CleanupOperationResult(string Operation, string Status, string Detail, TimeSpan Duration);
public sealed record SkippedCleanupItem(string Path, string Reason);

public static partial class CleanupEngine
{
    private const uint SherbNoConfirmation = 0x00000001;
    private const uint SherbNoProgressUi = 0x00000002;
    private const uint SherbNoSound = 0x00000004;

    [LibraryImport("shell32.dll", EntryPoint = "SHEmptyRecycleBinW", StringMarshalling = StringMarshalling.Utf16)]
    private static partial uint SHEmptyRecycleBin(IntPtr hwnd, string? pszRootPath, uint dwFlags);

    [LibraryImport("dnsapi.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool DnsFlushResolverCache();

    // Newer temp files may belong to a running installer or an unfinished task.
    private static readonly TimeSpan TempMinimumAge = TimeSpan.FromHours(24);

    // Once every app is closed, only very recent files in the user's own Temp folder can still be needed.
    private static readonly TimeSpan ClosedAppsTempAge = TimeSpan.FromHours(1);

    // The Portable edition runs from files that .NET unpacks here.
    private static readonly string UnpackedAppFolder = Path.Combine(Path.GetTempPath(), ".net");

    private static readonly string[] FirefoxCacheSubdirs = ["cache2", "startupCache", "thumbnails"];

    private static readonly EnumerationOptions SafeEnumOpts = new()
    {
        AttributesToSkip = FileAttributes.ReparsePoint,
        IgnoreInaccessible = true
    };

    // Used while cleaning, so a folder that Windows blocks is reported instead of silently skipped.
    private static readonly EnumerationOptions StrictEnumOpts = new()
    {
        AttributesToSkip = FileAttributes.ReparsePoint,
        IgnoreInaccessible = false
    };

    private readonly record struct CleanTarget(string Path, DateTime? CutoffUtc = null);

    public static List<BrowserProfileInfo> DetectInstalledBrowsers()
    {
        string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        List<BrowserProfileInfo> candidates =
        [
            new() { Name = "Google Chrome", BasePath = Path.Combine(localApp, @"Google\Chrome\User Data") },
            new() { Name = "Microsoft Edge", BasePath = Path.Combine(localApp, @"Microsoft\Edge\User Data") },
            new() { Name = "Brave Browser", BasePath = Path.Combine(localApp, @"BraveSoftware\Brave-Browser\User Data") },
            new() { Name = "Vivaldi", BasePath = Path.Combine(localApp, @"Vivaldi\User Data") },
            new() { Name = "Opera", BasePath = Path.Combine(localApp, @"Opera Software\Opera Stable") },
            new() { Name = "Opera GX", BasePath = Path.Combine(localApp, @"Opera Software\Opera GX Stable") },
            new() { Name = "Mozilla Firefox", BasePath = Path.Combine(localApp, @"Mozilla\Firefox\Profiles"), IsFirefox = true }
        ];

        return [.. candidates.Where(b => Directory.Exists(b.BasePath))];
    }

    private static IEnumerable<CleanTarget> ToTargets(IEnumerable<string> folders) => folders.Select(folder => new CleanTarget(folder));

    public static IEnumerable<string> UniqueFolders(IEnumerable<string> folders) =>
        folders.Select(folder => Path.TrimEndingDirectorySeparator(folder))
               .Distinct(StringComparer.OrdinalIgnoreCase);

    internal static bool FlushDnsCacheNative()
    {
        try
        {
            return DnsFlushResolverCache();
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Counts the Windows DNS cache entries, or returns null if Windows does not answer.</summary>
    private static async Task<int?> CountDnsEntriesAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await Task.Run(CountDnsEntries, cancellationToken).WaitAsync(TimeSpan.FromSeconds(5), cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // The count is only extra information, so a problem with it must not stop the cleanup.
            return null;
        }
    }

    // Reads the same Windows list as the PowerShell command Get-DnsClientCache.
    private static int? CountDnsEntries()
    {
        if (Type.GetTypeFromProgID("WbemScripting.SWbemLocator") is not Type type || Activator.CreateInstance(type) is not object instance)
        {
            return null;
        }

        dynamic locator = instance;
        dynamic service = locator.ConnectServer(".", @"root\StandardCimv2");
        return (int)service.ExecQuery("SELECT * FROM MSFT_DNSClientCache").Count;
    }

    /// <summary>
    /// Decides whether a DNS flush can be trusted. Newer Windows versions report success to a normal user without
    /// flushing anything, and show that user an empty list. A few entries always remain, even after a real flush.
    /// </summary>
    public static (string status, string detail) DescribeDnsFlush(bool accepted, int? before, int? after, bool isAdministrator)
    {
        if (!accepted)
        {
            return ("Failed", "Windows did not clear the DNS cache");
        }

        if (!isAdministrator && (before is null or 0))
        {
            return ("Not done", "this version of Windows allows it only for Administrators");
        }

        return ("Succeeded", before is null || after is null ? "flushed, but the entries could not be counted" : $"{before} entries before, {after} after");
    }

    private static IEnumerable<CleanTarget> GetTempTargets(TimeSpan userTempAge)
    {
        DateTime now = DateTime.UtcNow;
        string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        CleanTarget[] targets =
        [
            // Services keep running, so the shared folders always use the longer limit.
            new(Path.Combine(windows, "Temp"), now - TempMinimumAge),
            new(Path.Combine(windows, "SystemTemp"), now - TempMinimumAge),
            new(Path.TrimEndingDirectorySeparator(Path.GetTempPath()), now - userTempAge)
        ];
        return targets.DistinctBy(target => target.Path, StringComparer.OrdinalIgnoreCase);
    }

    private static TimeSpan GetUserTempAge(bool appsClosed) =>
        appsClosed && !ProcessManager.IsInstallerRunning() && !IsTempNeededAfterRestart() ? ClosedAppsTempAge : TempMinimumAge;

    // Installers can leave files in Temp that Windows moves into place at the next restart.
    private static bool IsTempNeededAfterRestart()
    {
        try
        {
            using RegistryKey? session = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager");
            return session?.GetValue("PendingFileRenameOperations") is string[] files &&
                files.Any(file => file.Contains(@"\Temp\", StringComparison.OrdinalIgnoreCase));
        }
        catch (Exception ex) when (ex is SecurityException or UnauthorizedAccessException or IOException)
        {
            return true;
        }
    }

    public static bool IsWindowsUpdateInstalling()
    {
        Process[] workers = Process.GetProcessesByName("TiWorker");
        foreach (Process worker in workers)
        {
            worker.Dispose();
        }

        return workers.Length > 0;
    }

    public static IEnumerable<string> GetSystemCacheFolders(CleanupOptions opts)
    {
        ArgumentNullException.ThrowIfNull(opts);
        IEnumerable<string> detailed = opts.CleanDetailedSystem ? GetDetailedSystemFolders() : [];
        IEnumerable<string> protectedCaches = opts.CleanProtectedCaches ? GetProtectedCacheFolders() : [];
        return detailed.Concat(protectedCaches);
    }

    private static IEnumerable<string> GetDetailedSystemFolders()
    {
        string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        yield return Path.Combine(localApp, "CrashDumps");
        yield return Path.Combine(localApp, @"Microsoft\Windows\WER");

        string shared = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), @"Microsoft\Windows\WER");
        yield return Path.Combine(shared, "ReportArchive");
        yield return Path.Combine(shared, "ReportQueue");
        yield return Path.Combine(shared, "Temp");

        if (!AppRuntime.IsStoreEdition)
        {
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            yield return Path.Combine(windows, "Minidump");
            yield return Path.Combine(windows, "LiveKernelReports");
            yield return Path.Combine(windows, "MEMORY.DMP");
        }
    }

    private static IEnumerable<string> GetProtectedCacheFolders()
    {
        if (!AppRuntime.IsStoreEdition && SystemTelemetry.IsAdministrator())
        {
            string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (!string.IsNullOrWhiteSpace(winDir))
            {
                yield return Path.Combine(winDir, "Prefetch");
                yield return Path.Combine(winDir, @"SoftwareDistribution\Download");
                yield return Path.Combine(winDir, @"SoftwareDistribution\DeliveryOptimization\Cache");
            }
        }
    }

    private static IEnumerable<string> GetShaderAndThumbFolders()
    {
        string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        yield return Path.Combine(localApp, "D3DSCache");
        yield return Path.Combine(localApp, @"NVIDIA\DXCache");
        yield return Path.Combine(localApp, @"NVIDIA\GLCache");
        yield return Path.Combine(localApp, @"AMD\DxCache");
        yield return Path.Combine(localApp, @"AMD\DxcCache");
        yield return Path.Combine(localApp, @"AMD\GLCache");
        yield return Path.Combine(localApp, @"AMD\VkCache");

        string localLow = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), @"AppData\LocalLow");
        yield return Path.Combine(localLow, @"NVIDIA\PerDriverVersion\DXCache");
        yield return Path.Combine(localLow, @"Intel\ShaderCache");
    }

    private static IEnumerable<string> GetBrowserCacheFolders(IEnumerable<BrowserProfileInfo> browsers) =>
        UniqueFolders(EnumerateBrowserCacheFolders(browsers));

    private static IEnumerable<string> EnumerateBrowserCacheFolders(IEnumerable<BrowserProfileInfo> browsers)
    {
        foreach (BrowserProfileInfo browser in browsers.Where(x => x.Enabled && Directory.Exists(x.BasePath)))
        {
            if (browser.IsFirefox)
            {
                foreach (string profileDir in SafeGetDirectories(browser.BasePath))
                {
                    foreach (string sub in FirefoxCacheSubdirs)
                    {
                        yield return Path.Combine(profileDir, sub);
                    }
                }
            }
            else
            {
                foreach (string folder in GetBrowserDataFolders(browser).SelectMany(root => AppCacheLocator.GetChromiumCaches(root, includeSiteData: true)))
                {
                    yield return folder;
                }
            }
        }
    }

    // Opera keeps part of its cache in a second folder with the same name under Roaming.
    private static IEnumerable<string> GetBrowserDataFolders(BrowserProfileInfo browser)
    {
        yield return browser.BasePath;

        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData) + Path.DirectorySeparatorChar;
        if (browser.BasePath.StartsWith(local, StringComparison.OrdinalIgnoreCase))
        {
            string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            yield return Path.Combine(roaming, browser.BasePath[local.Length..]);
        }
    }

    private static AppCacheResult FindAppCaches(CleanupOptions opts, bool appsWillClose, CancellationToken cancellationToken) =>
        AppCacheLocator.Find(opts.Browsers.SelectMany(GetBrowserDataFolders), appsWillClose, cancellationToken);

    private static string[] SafeGetDirectories(string path)
    {
        try
        {
            return Directory.GetDirectories(path);
        }
        catch
        {
            return [];
        }
    }

    private static bool IsReparsePoint(string path)
    {
        try
        {
            return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
        }
        catch
        {
            return true;
        }
    }

    // Creation time matters too: unpacked files can keep an old modified time.
    private static bool IsNewerThan(FileSystemInfo item, DateTime? cutoffUtc) =>
        cutoffUtc is DateTime cutoff && (item.CreationTimeUtc > cutoff || item.LastWriteTimeUtc > cutoff);

    public static long MeasureDirectorySize(string dir, DateTime? cutoffUtc, CancellationToken cancellationToken)
    {
        if (File.Exists(dir))
        {
            try
            {
                return new FileInfo(dir).Length;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                return 0;
            }
        }

        if (!Directory.Exists(dir) || IsReparsePoint(dir))
        {
            return 0;
        }

        long total = 0;
        var stack = new Stack<(string path, int depth)>();
        stack.Push((dir, 0));

        while (stack.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (current, depth) = stack.Pop();
            if (depth > 32 || IsReparsePoint(current))
            {
                continue;
            }

            try
            {
                foreach (string file in Directory.EnumerateFiles(current, "*", SafeEnumOpts))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        if (!IsReparsePoint(file))
                        {
                            var info = new FileInfo(file);
                            if (!IsNewerThan(info, cutoffUtc))
                            {
                                total += info.Length;
                            }
                        }
                    }
                    catch
                    {
                        // Skip files removed or locked mid-scan.
                    }
                }

                foreach (string sub in Directory.EnumerateDirectories(current, "*", SafeEnumOpts))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (!IsReparsePoint(sub) && !sub.Equals(UnpackedAppFolder, StringComparison.OrdinalIgnoreCase))
                    {
                        stack.Push((sub, depth + 1));
                    }
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                // Ignore directories that cannot be enumerated.
            }
        }

        return total;
    }

    // Cleans one file that has a fixed place, such as the full Windows memory dump.
    private static (long bytesFreed, int filesDeleted, int filesSkipped, List<SkippedCleanupItem> skippedItems, int blocked) CleanFile(string path)
    {
        try
        {
            long length = new FileInfo(path).Length;
            bool deleted = Path.GetDirectoryName(path) is string folder &&
                SafeDelete.ResolveFolder(folder) is string finalRoot &&
                SafeDelete.TryDelete(path, finalRoot);
            return deleted ? (length, 1, 0, [], 0) : (0, 0, 0, [], 0);
        }
        catch (UnauthorizedAccessException)
        {
            return (0, 0, 0, [], 1);
        }
        catch (IOException)
        {
            return (0, 0, 1, [new(path, "File is locked or unavailable")], 0);
        }
    }

    public static (long bytesFreed, int filesDeleted, int filesSkipped, List<SkippedCleanupItem> skippedItems, int blocked) CleanDirectoryContents(string rootDir, DateTime? cutoffUtc, CancellationToken cancellationToken)
    {
        if (File.Exists(rootDir))
        {
            return CleanFile(rootDir);
        }

        if (!Directory.Exists(rootDir) || IsReparsePoint(rootDir))
        {
            return (0, 0, 0, [], 0);
        }

        if (SafeDelete.ResolveFolder(rootDir) is not { } finalRoot)
        {
            return (0, 0, 0, [], 1);
        }

        long freed = 0;
        int deleted = 0;
        int skipped = 0;
        int blocked = 0;
        var skippedItems = new List<SkippedCleanupItem>();

        var walk = new Stack<(string path, int depth)>();
        var dirsToRemove = new Stack<string>();
        walk.Push((rootDir, 0));

        while (walk.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (current, depth) = walk.Pop();
            if (depth > 32 || IsReparsePoint(current))
            {
                continue;
            }

            try
            {
                foreach (string file in Directory.EnumerateFiles(current, "*", StrictEnumOpts))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    try
                    {
                        FileAttributes attrs = File.GetAttributes(file);
                        if ((attrs & FileAttributes.ReparsePoint) != 0)
                        {
                            continue;
                        }

                        var info = new FileInfo(file);
                        if (IsNewerThan(info, cutoffUtc))
                        {
                            continue;
                        }

                        long len = info.Length;
                        if (SafeDelete.TryDelete(file, finalRoot))
                        {
                            freed += len;
                            deleted++;
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        throw;
                    }
                    catch (UnauthorizedAccessException)
                    {
                        skipped++;
                        if (skippedItems.Count < 100)
                        {
                            skippedItems.Add(new(file, "Access denied or locked"));
                        }
                    }
                    catch (IOException)
                    {
                        skipped++;
                        if (skippedItems.Count < 100)
                        {
                            skippedItems.Add(new(file, "File is locked or unavailable"));
                        }
                    }
                    catch
                    {
                        skipped++;
                        if (skippedItems.Count < 100)
                        {
                            skippedItems.Add(new(file, "Delete failed"));
                        }
                    }
                }

                foreach (string sub in Directory.EnumerateDirectories(current, "*", StrictEnumOpts))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (IsReparsePoint(sub) || sub.Equals(UnpackedAppFolder, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    walk.Push((sub, depth + 1));

                    // Read the age now: deleting files inside changes the folder's modified time.
                    if (!IsNewerThan(new DirectoryInfo(sub), cutoffUtc))
                    {
                        dirsToRemove.Push(sub);
                    }
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (UnauthorizedAccessException)
            {
                blocked++;
            }
            catch
            {
                skipped++;
                if (skippedItems.Count < 100)
                {
                    skippedItems.Add(new(current, "Directory could not be enumerated"));
                }
            }
        }

        while (dirsToRemove.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            string sub = dirsToRemove.Pop();
            try
            {
                SafeDelete.TryDelete(sub, finalRoot);
            }
            catch
            {
                // Leave non-empty or locked subdirectories intact.
            }
        }

        return (freed, deleted, skipped, skippedItems, blocked);
    }

    public static Task<ScanReport> ScanAsync(CleanupOptions opts, IProgress<(int pct, string msg)>? progress = null, CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report((15, "Checking running user & startup apps..."));
            List<string> runningApps = [];
            if (opts.KillBackgroundApps)
            {
                UserAppList apps = ProcessManager.GetUserApps();
                runningApps = [.. apps.Open, .. apps.Background];
            }

            long tempBytes = 0;
            if (opts.CleanNormalTemp)
            {
                cancellationToken.ThrowIfCancellationRequested();
                progress?.Report((38, "Scanning %TEMP% and Windows\\Temp..."));
                tempBytes = GetTempTargets(GetUserTempAge(appsClosed: opts.KillBackgroundApps))
                    .Sum(target => MeasureDirectorySize(target.Path, target.CutoffUtc, cancellationToken));
            }

            long browserBytes = 0;
            if (opts.CleanBrowsers)
            {
                cancellationToken.ThrowIfCancellationRequested();
                progress?.Report((64, "Inspecting all detected browser caches..."));
                browserBytes = GetBrowserCacheFolders(opts.Browsers).Sum(folder => MeasureDirectorySize(folder, null, cancellationToken));
            }

            long appBytes = 0;
            if (opts.CleanAppCaches)
            {
                cancellationToken.ThrowIfCancellationRequested();
                progress?.Report((74, "Finding app and developer tool caches..."));
                appBytes = UniqueFolders(FindAppCaches(opts, appsWillClose: opts.KillBackgroundApps, cancellationToken).Folders).Sum(folder => MeasureDirectorySize(folder, null, cancellationToken));
            }

            long sysBytes = 0;
            if (opts.CleanDetailedSystem || opts.CleanProtectedCaches)
            {
                cancellationToken.ThrowIfCancellationRequested();
                progress?.Report((84, "Measuring system crash & error caches..."));
                sysBytes = GetSystemCacheFolders(opts).Sum(folder => MeasureDirectorySize(folder, null, cancellationToken));
            }

            long shaderBytes = 0;
            if (opts.CleanShaderAndThumbnails)
            {
                cancellationToken.ThrowIfCancellationRequested();
                progress?.Report((95, "Checking graphics shader caches..."));
                shaderBytes = GetShaderAndThumbFolders().Sum(folder => MeasureDirectorySize(folder, null, cancellationToken));
            }

            progress?.Report((100, "Scan complete."));
            return new ScanReport(tempBytes, browserBytes, sysBytes, shaderBytes, runningApps, appBytes);
        }, cancellationToken);
    }

    public static async Task<CleanReport> ExecuteCleanAsync(CleanupOptions opts, IProgress<(int pct, string msg)>? progress = null, long estimatedBytes = 0, Func<IReadOnlyList<string>, Task<bool>>? confirmForceClose = null, CancellationToken cancellationToken = default)
    {
        var timer = Stopwatch.StartNew();
        var operations = new List<CleanupOperationResult>();

        int appsClosed = 0;
        var appsNotClosed = new List<string>();
        if (opts.KillBackgroundApps)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var appTimer = Stopwatch.StartNew();
            progress?.Report((15, "Closing open and background apps..."));
            ProcessCloseReport closeReport = await ProcessManager.CloseUserAppsAsync(confirmForceClose, cancellationToken).ConfigureAwait(false);
            appTimer.Stop();
            appsClosed = closeReport.Closed.Count;
            appsNotClosed.AddRange(closeReport.NotClosed);
            operations.Add(new CleanupOperationResult(
                "Background Applications",
                appsNotClosed.Count == 0 ? "Completed" : "Partial",
                $"{DescribeApps(closeReport.Closed)} closed; {DescribeApps(appsNotClosed)} still running",
                appTimer.Elapsed));
        }

        long totalFreed = 0;
        int totalFiles = 0;
        int totalSkipped = 0;
        var skippedItems = new List<SkippedCleanupItem>();

        await Task.Run(() =>
        {
            void CleanGroup(string name, int percent, string message, IEnumerable<CleanTarget> targets, IReadOnlyList<SkippedCleanupItem>? leftAlone = null, string note = "")
            {
                cancellationToken.ThrowIfCancellationRequested();
                var operationTimer = Stopwatch.StartNew();
                int opFiles = 0;
                int opSkipped = 0;
                int opBlocked = 0;
                progress?.Report((percent, message));
                foreach (CleanTarget target in targets)
                {
                    var (b, f, s, items, blocked) = CleanDirectoryContents(target.Path, target.CutoffUtc, cancellationToken);
                    opBlocked += blocked;
                    totalFreed += b;
                    totalFiles += f;
                    totalSkipped += s;
                    opFiles += f;
                    opSkipped += s;
                    skippedItems.AddRange(items);
                }

                if (leftAlone is not null)
                {
                    totalSkipped += leftAlone.Count;
                    opSkipped += leftAlone.Count;
                    skippedItems.AddRange(leftAlone);
                }

                string detail = $"{opFiles} deleted; {opSkipped} skipped{note}";
                if (opBlocked > 0)
                {
                    detail += SystemTelemetry.IsAdministrator() ? $"; {opBlocked} protected by Windows" : $"; {opBlocked} need Administrator rights";
                }

                operationTimer.Stop();
                operations.Add(new CleanupOperationResult(name, opSkipped == 0 ? "Succeeded" : "Partial", detail, operationTimer.Elapsed));
            }

            if (opts.CleanNormalTemp)
            {
                TimeSpan userTempAge = GetUserTempAge(appsClosed: opts.KillBackgroundApps && appsNotClosed.Count == 0);
                CleanGroup("Windows Temp", 35, "Cleaning %TEMP% & Windows\\Temp...", GetTempTargets(userTempAge), note: $"; kept your files from the last {userTempAge.TotalHours:0} h");
            }

            if (opts.CleanBrowsers)
            {
                CleanGroup("Browser Cache", 55, "Cleaning all internet browser caches...", ToTargets(GetBrowserCacheFolders(opts.Browsers)));
            }

            if (opts.CleanAppCaches)
            {
                AppCacheResult caches = FindAppCaches(opts, appsWillClose: false, cancellationToken);
                CleanGroup("App Caches", 64, "Cleaning app and developer tool caches...", ToTargets(UniqueFolders(caches.Folders)), leftAlone: caches.LeftAlone);
            }

            if (opts.CleanDetailedSystem || opts.CleanProtectedCaches)
            {
                CleanGroup("Detailed System Cache", 72, "Cleaning error reports and crash dumps...", ToTargets(GetSystemCacheFolders(opts)));
            }

            if (opts.CleanShaderAndThumbnails)
            {
                CleanGroup("Shader Cache", 80, "Cleaning graphics shader caches...", ToTargets(GetShaderAndThumbFolders()));
            }
        }, cancellationToken).ConfigureAwait(false);

        bool dnsFlushed = false;
        int dnsAttempts = 0;
        if (opts.FlushDns)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var operationTimer = Stopwatch.StartNew();
            progress?.Report((86, "Flushing Windows DNS resolver cache..."));
            int? entriesBefore = await CountDnsEntriesAsync(cancellationToken).ConfigureAwait(false);
            (bool accepted, dnsAttempts) = await FlushDnsCacheAsync(cancellationToken).ConfigureAwait(false);
            int? entriesAfter = await CountDnsEntriesAsync(cancellationToken).ConfigureAwait(false);
            (string status, string detail) = DescribeDnsFlush(accepted, entriesBefore, entriesAfter, SystemTelemetry.IsAdministrator());
            dnsFlushed = status == "Succeeded";
            operationTimer.Stop();
            operations.Add(new CleanupOperationResult(
                "DNS Flush",
                status,
                detail,
                operationTimer.Elapsed));
        }

        bool recycleEmptied = false;
        if (opts.EmptyRecycleBin)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var operationTimer = Stopwatch.StartNew();
            progress?.Report((90, "Emptying Windows Recycle Bin..."));
            recycleEmptied = await Task.Run(() =>
            {
                uint hr = SHEmptyRecycleBin(IntPtr.Zero, null, SherbNoConfirmation | SherbNoProgressUi | SherbNoSound);
                return hr == 0 || hr == 0x8000FFFF;
            }, cancellationToken).ConfigureAwait(false);
            operationTimer.Stop();
            operations.Add(new CleanupOperationResult(
                "Recycle Bin",
                recycleEmptied ? "Succeeded" : "Failed",
                recycleEmptied ? "Recycle Bin emptied" : "Recycle Bin could not be emptied",
                operationTimer.Elapsed));
        }

        MemoryCleanResult? memRes = null;
        if (opts.RunStandbyMemoryCleaner || opts.QuickRamTrimOnly)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var operationTimer = Stopwatch.StartNew();
            bool wantKernelStandby = opts.RunStandbyMemoryCleaner && !AppRuntime.IsStoreEdition;
            progress?.Report((95, wantKernelStandby ? "Running Standby Memory Cleaner..." : "Trimming idle working sets..."));
            memRes = await NativeMemoryEngine.CleanMemoryAsync(includeStandbyPurge: wantKernelStandby, cancellationToken: cancellationToken).ConfigureAwait(false);
            operationTimer.Stop();
            string memStatus = (!wantKernelStandby || memRes.KernelStandbyPurged) ? "Succeeded" : "Partial";
            operations.Add(new CleanupOperationResult("Memory Cleanup", memStatus, $"{memRes.ProcessesTrimmed} processes trimmed", operationTimer.Elapsed));
        }

        progress?.Report((100, "Optimization finished."));
        timer.Stop();
        return new CleanReport(
            totalFreed,
            totalFiles,
            totalSkipped,
            appsClosed,
            appsNotClosed,
            [.. skippedItems.Take(100)],
            dnsFlushed,
            dnsAttempts,
            recycleEmptied,
            memRes,
            estimatedBytes,
            timer.Elapsed,
            operations);
    }

    private static string DescribeApps(IReadOnlyList<string> names) =>
        names.Count == 0 ? "0" : $"{names.Count} ({string.Join(", ", names)})";

    private static async Task<(bool success, int attempts)> FlushDnsCacheAsync(CancellationToken cancellationToken)
    {
        for (int attempt = 1; attempt <= 2; attempt++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            bool success = await Task.Run(FlushDnsCacheNative, cancellationToken).ConfigureAwait(false);
            if (success)
            {
                return (true, attempt);
            }

            if (attempt < 2)
            {
                await Task.Delay(250, cancellationToken).ConfigureAwait(false);
            }
        }

        return (false, 2);
    }
}
