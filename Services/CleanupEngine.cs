using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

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
    bool CleanProtectedCaches = false);

public sealed record ScanReport(
    long NormalTempBytes,
    long BrowserCacheBytes,
    long DetailedSystemBytes,
    long ShaderThumbBytes,
    List<string> RunningUserApps)
{
    public long TotalBytes => NormalTempBytes + BrowserCacheBytes + DetailedSystemBytes + ShaderThumbBytes;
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

    private static readonly string[] ChromiumCacheSubdirs =
    [
        "Cache", "Code Cache", "GPUCache", "ShaderCache", @"Service Worker\CacheStorage"
    ];

    private static readonly EnumerationOptions SafeEnumOpts = new()
    {
        AttributesToSkip = FileAttributes.ReparsePoint,
        IgnoreInaccessible = true
    };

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

    private static IEnumerable<string> GetNormalTempFolders() =>
        UniqueFolders(EnumerateTempFolders());

    private static IEnumerable<string> EnumerateTempFolders()
    {
        string userTemp = Path.GetTempPath();
        if (!string.IsNullOrWhiteSpace(userTemp))
        {
            yield return userTemp;
        }

        string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
        if (!string.IsNullOrWhiteSpace(winDir))
        {
            yield return Path.Combine(winDir, "Temp");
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
                    yield return Path.Combine(profileDir, "cache2");
                }
            }
            else
            {
                foreach (string sub in ChromiumCacheSubdirs)
                {
                    yield return Path.Combine(browser.BasePath, sub);
                }

                foreach (string profileDir in SafeGetDirectories(browser.BasePath))
                {
                    string name = Path.GetFileName(profileDir);
                    if (name.Equals("Default", StringComparison.OrdinalIgnoreCase) ||
                        name.StartsWith("Profile ", StringComparison.OrdinalIgnoreCase))
                    {
                        foreach (string sub in ChromiumCacheSubdirs)
                        {
                            yield return Path.Combine(profileDir, sub);
                        }
                    }
                }
            }
        }
    }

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
                    if (!IsReparsePoint(sub))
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

    public static (long bytesFreed, int filesDeleted, int filesSkipped, List<SkippedCleanupItem> skippedItems) CleanDirectoryContents(string rootDir, DateTime? cutoffUtc, CancellationToken cancellationToken)
    {
        if (!Directory.Exists(rootDir) || IsReparsePoint(rootDir))
        {
            return (0, 0, 0, []);
        }

        long freed = 0;
        int deleted = 0;
        int skipped = 0;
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
                foreach (string file in Directory.EnumerateFiles(current, "*", SafeEnumOpts))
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
                        if ((attrs & (FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System)) != 0)
                        {
                            File.SetAttributes(file, FileAttributes.Normal);
                        }

                        File.Delete(file);
                        freed += len;
                        deleted++;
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

                foreach (string sub in Directory.EnumerateDirectories(current, "*", SafeEnumOpts))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    if (IsReparsePoint(sub))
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
                if (!IsReparsePoint(sub))
                {
                    Directory.Delete(sub, false);
                }
            }
            catch
            {
                // Leave non-empty or locked subdirectories intact.
            }
        }

        return (freed, deleted, skipped, skippedItems);
    }

    public static Task<ScanReport> ScanAsync(CleanupOptions opts, IProgress<(int pct, string msg)>? progress = null, CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();
            progress?.Report((15, "Checking running user & startup apps..."));
            List<string> runningApps = opts.KillBackgroundApps ? ProcessManager.GetRunningUserAppNames() : [];

            long tempBytes = 0;
            if (opts.CleanNormalTemp)
            {
                cancellationToken.ThrowIfCancellationRequested();
                progress?.Report((38, "Scanning %TEMP% and Windows\\Temp..."));
                DateTime cutoffUtc = DateTime.UtcNow - TempMinimumAge;
                tempBytes = GetNormalTempFolders().Sum(folder => MeasureDirectorySize(folder, cutoffUtc, cancellationToken));
            }

            long browserBytes = 0;
            if (opts.CleanBrowsers)
            {
                cancellationToken.ThrowIfCancellationRequested();
                progress?.Report((64, "Inspecting all detected browser caches..."));
                browserBytes = GetBrowserCacheFolders(opts.Browsers).Sum(folder => MeasureDirectorySize(folder, null, cancellationToken));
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
                progress?.Report((95, "Checking DirectX shader & thumbnail caches..."));
                shaderBytes = GetShaderAndThumbFolders().Sum(folder => MeasureDirectorySize(folder, null, cancellationToken));
            }

            progress?.Report((100, "Scan complete."));
            return new ScanReport(tempBytes, browserBytes, sysBytes, shaderBytes, runningApps);
        }, cancellationToken);
    }

    public static async Task<CleanReport> ExecuteCleanAsync(CleanupOptions opts, IProgress<(int pct, string msg)>? progress = null, long estimatedBytes = 0, CancellationToken cancellationToken = default)
    {
        var timer = Stopwatch.StartNew();
        var operations = new List<CleanupOperationResult>();

        int appsClosed = 0;
        var appsNotClosed = new List<string>();
        if (opts.KillBackgroundApps)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var appTimer = Stopwatch.StartNew();
            progress?.Report((15, "Closing user & startup background apps safely..."));
            ProcessCloseReport closeReport = await ProcessManager.ShutdownUserAndBackgroundAppsAsync(cancellationToken).ConfigureAwait(false);
            appTimer.Stop();
            appsClosed = closeReport.Closed;
            appsNotClosed.AddRange(closeReport.NotClosed);
            operations.Add(new CleanupOperationResult(
                "Background Applications",
                appsNotClosed.Count == 0 ? "Completed" : "Partial",
                $"{appsClosed} closed; {appsNotClosed.Count} remained open",
                appTimer.Elapsed));
        }

        long totalFreed = 0;
        int totalFiles = 0;
        int totalSkipped = 0;
        var skippedItems = new List<SkippedCleanupItem>();

        await Task.Run(() =>
        {
            if (opts.CleanNormalTemp)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var operationTimer = Stopwatch.StartNew();
                int opFiles = 0;
                int opSkipped = 0;
                progress?.Report((35, "Cleaning %TEMP% & Windows\\Temp..."));
                DateTime cutoffUtc = DateTime.UtcNow - TempMinimumAge;
                foreach (string folder in GetNormalTempFolders())
                {
                    var (b, f, s, items) = CleanDirectoryContents(folder, cutoffUtc, cancellationToken);
                    totalFreed += b;
                    totalFiles += f;
                    totalSkipped += s;
                    opFiles += f;
                    opSkipped += s;
                    skippedItems.AddRange(items);
                }

                operationTimer.Stop();
                operations.Add(new CleanupOperationResult("Windows Temp", opSkipped == 0 ? "Succeeded" : "Partial", $"{opFiles} deleted; {opSkipped} skipped", operationTimer.Elapsed));
            }

            if (opts.CleanBrowsers)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var operationTimer = Stopwatch.StartNew();
                int opFiles = 0;
                int opSkipped = 0;
                progress?.Report((55, "Cleaning all internet browser caches..."));
                foreach (string folder in GetBrowserCacheFolders(opts.Browsers))
                {
                    var (b, f, s, items) = CleanDirectoryContents(folder, null, cancellationToken);
                    totalFreed += b;
                    totalFiles += f;
                    totalSkipped += s;
                    opFiles += f;
                    opSkipped += s;
                    skippedItems.AddRange(items);
                }

                operationTimer.Stop();
                operations.Add(new CleanupOperationResult("Browser Cache", opSkipped == 0 ? "Succeeded" : "Partial", $"{opFiles} deleted; {opSkipped} skipped", operationTimer.Elapsed));
            }

            if (opts.CleanDetailedSystem || opts.CleanProtectedCaches)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var operationTimer = Stopwatch.StartNew();
                int opFiles = 0;
                int opSkipped = 0;
                progress?.Report((72, "Cleaning detailed Windows system caches..."));
                foreach (string folder in GetSystemCacheFolders(opts))
                {
                    var (b, f, s, items) = CleanDirectoryContents(folder, null, cancellationToken);
                    totalFreed += b;
                    totalFiles += f;
                    totalSkipped += s;
                    opFiles += f;
                    opSkipped += s;
                    skippedItems.AddRange(items);
                }

                operationTimer.Stop();
                operations.Add(new CleanupOperationResult("Detailed System Cache", opSkipped == 0 ? "Succeeded" : "Partial", $"{opFiles} deleted; {opSkipped} skipped", operationTimer.Elapsed));
            }

            if (opts.CleanShaderAndThumbnails)
            {
                cancellationToken.ThrowIfCancellationRequested();
                var operationTimer = Stopwatch.StartNew();
                int opFiles = 0;
                int opSkipped = 0;
                progress?.Report((80, "Cleaning DirectX shader cache..."));
                foreach (string folder in GetShaderAndThumbFolders())
                {
                    var (b, f, s, items) = CleanDirectoryContents(folder, null, cancellationToken);
                    totalFreed += b;
                    totalFiles += f;
                    totalSkipped += s;
                    opFiles += f;
                    opSkipped += s;
                    skippedItems.AddRange(items);
                }

                operationTimer.Stop();
                operations.Add(new CleanupOperationResult("Shader Cache", opSkipped == 0 ? "Succeeded" : "Partial", $"{opFiles} deleted; {opSkipped} skipped", operationTimer.Elapsed));
            }
        }, cancellationToken).ConfigureAwait(false);

        bool dnsFlushed = false;
        int dnsAttempts = 0;
        if (opts.FlushDns)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var operationTimer = Stopwatch.StartNew();
            progress?.Report((86, "Flushing Windows DNS resolver cache..."));
            (dnsFlushed, dnsAttempts) = await FlushDnsCacheAsync(cancellationToken).ConfigureAwait(false);
            operationTimer.Stop();
            operations.Add(new CleanupOperationResult(
                "DNS Flush",
                dnsFlushed ? "Succeeded" : "Failed",
                dnsFlushed ? $"DNS cache flushed after {dnsAttempts} attempt(s)" : $"Windows DNS cache flush failed after {dnsAttempts} attempt(s)",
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
