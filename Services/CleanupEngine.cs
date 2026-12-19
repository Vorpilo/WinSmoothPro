using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace WinSmoothPro.Services
{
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
        List<BrowserProfileInfo> Browsers);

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
        int AppsClosed,
        bool DnsFlushed,
        bool RecycleBinEmptied,
        MemoryCleanResult? MemoryResult);

    public static class CleanupEngine
    {
        private const uint SHERB_NOCONFIRMATION = 0x00000001;
        private const uint SHERB_NOPROGRESSUI = 0x00000002;
        private const uint SHERB_NOSOUND = 0x00000004;

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern uint SHEmptyRecycleBin(IntPtr hwnd, string? pszRootPath, uint dwFlags);

        private static readonly string[] ChromiumCacheSubdirs =
        {
            "Cache", "Code Cache", "GPUCache", "ShaderCache", @"Service Worker\CacheStorage"
        };

        public static List<BrowserProfileInfo> DetectInstalledBrowsers()
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            var candidates = new List<BrowserProfileInfo>
            {
                new() { Name = "Google Chrome", BasePath = Path.Combine(localApp, @"Google\Chrome\User Data") },
                new() { Name = "Microsoft Edge", BasePath = Path.Combine(localApp, @"Microsoft\Edge\User Data") },
                new() { Name = "Brave Browser", BasePath = Path.Combine(localApp, @"BraveSoftware\Brave-Browser\User Data") },
                new() { Name = "Vivaldi", BasePath = Path.Combine(localApp, @"Vivaldi\User Data") },
                new() { Name = "Opera", BasePath = Path.Combine(localApp, @"Opera Software\Opera Stable") },
                new() { Name = "Opera GX", BasePath = Path.Combine(localApp, @"Opera Software\Opera GX Stable") },
                new() { Name = "Mozilla Firefox", BasePath = Path.Combine(localApp, @"Mozilla\Firefox\Profiles"), IsFirefox = true }
            };

            return candidates.Where(b => Directory.Exists(b.BasePath)).ToList();
        }

        private static IEnumerable<string> GetNormalTempFolders() =>
            UniqueFolders(EnumerateTempFolders());

        public static IEnumerable<string> UniqueFolders(IEnumerable<string> folders) =>
            folders.Select(folder => Path.TrimEndingDirectorySeparator(folder))
                   .Distinct(StringComparer.OrdinalIgnoreCase);

        private static IEnumerable<string> EnumerateTempFolders()
        {
            string userTemp = Path.GetTempPath();
            if (!string.IsNullOrWhiteSpace(userTemp)) yield return userTemp;
            string winDir = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            if (!string.IsNullOrWhiteSpace(winDir)) yield return Path.Combine(winDir, "Temp");
        }

        private static IEnumerable<string> GetDetailedSystemFolders()
        {
            string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            yield return Path.Combine(localApp, "CrashDumps");
            yield return Path.Combine(localApp, @"Microsoft\Windows\WER");

            if (SystemTelemetry.IsAdministrator())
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
            foreach (var b in browsers.Where(x => x.Enabled && Directory.Exists(x.BasePath)))
            {
                if (b.IsFirefox)
                {
                    foreach (var profileDir in SafeGetDirectories(b.BasePath))
                    {
                        yield return Path.Combine(profileDir, "cache2");
                    }
                }
                else
                {
                    foreach (var sub in ChromiumCacheSubdirs)
                    {
                        yield return Path.Combine(b.BasePath, sub);
                    }
                    foreach (var profileDir in SafeGetDirectories(b.BasePath))
                    {
                        string name = Path.GetFileName(profileDir);
                        if (name.Equals("Default", StringComparison.OrdinalIgnoreCase) ||
                            name.StartsWith("Profile ", StringComparison.OrdinalIgnoreCase))
                        {
                            foreach (var sub in ChromiumCacheSubdirs)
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
            try { return Directory.GetDirectories(path); }
            catch { return Array.Empty<string>(); }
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

        private static readonly EnumerationOptions SafeEnumOpts = new()
        {
            AttributesToSkip = FileAttributes.ReparsePoint,
            IgnoreInaccessible = true
        };

        private static long MeasureDirectorySize(string dir)
        {
            if (!Directory.Exists(dir) || IsReparsePoint(dir)) return 0;
            long total = 0;
            var stack = new Stack<(string path, int depth)>();
            stack.Push((dir, 0));

            while (stack.Count > 0)
            {
                var (current, depth) = stack.Pop();
                if (depth > 32 || IsReparsePoint(current)) continue;
                try
                {
                    foreach (var file in Directory.EnumerateFiles(current, "*", SafeEnumOpts))
                    {
                        try
                        {
                            if (!IsReparsePoint(file)) total += new FileInfo(file).Length;
                        }
                        catch { }
                    }
                    foreach (var sub in Directory.EnumerateDirectories(current, "*", SafeEnumOpts))
                    {
                        if (!IsReparsePoint(sub)) stack.Push((sub, depth + 1));
                    }
                }
                catch { }
            }
            return total;
        }

        private static (long bytesFreed, int filesDeleted) CleanDirectoryContents(string rootDir)
        {
            if (!Directory.Exists(rootDir) || IsReparsePoint(rootDir)) return (0, 0);
            long freed = 0;
            int deleted = 0;

            var walk = new Stack<(string path, int depth)>();
            var dirsToRemove = new Stack<string>();
            walk.Push((rootDir, 0));

            while (walk.Count > 0)
            {
                var (current, depth) = walk.Pop();
                if (depth > 32 || IsReparsePoint(current)) continue;

                try
                {
                    foreach (var file in Directory.EnumerateFiles(current, "*", SafeEnumOpts))
                    {
                        try
                        {
                            if (IsReparsePoint(file)) continue;
                            long len = new FileInfo(file).Length;
                            File.SetAttributes(file, FileAttributes.Normal);
                            File.Delete(file);
                            freed += len;
                            deleted++;
                        }
                        catch { /* Locked by Windows/apps — safely skipped */ }
                    }

                    foreach (var sub in Directory.EnumerateDirectories(current, "*", SafeEnumOpts))
                    {
                        if (IsReparsePoint(sub)) continue;
                        walk.Push((sub, depth + 1));
                        dirsToRemove.Push(sub);
                    }
                }
                catch { }
            }

            while (dirsToRemove.Count > 0)
            {
                string sub = dirsToRemove.Pop();
                try
                {
                    if (!IsReparsePoint(sub)) Directory.Delete(sub, false);
                }
                catch { }
            }

            return (freed, deleted);
        }

        public static Task<ScanReport> ScanAsync(CleanupOptions opts, IProgress<(int pct, string msg)>? progress = null)
        {
            return Task.Run(() =>
            {
                progress?.Report((15, "Checking running user & startup apps..."));
                var runningApps = opts.KillBackgroundApps ? ProcessManager.GetRunningUserAppNames() : new List<string>();

                long tempBytes = 0;
                if (opts.CleanNormalTemp)
                {
                    progress?.Report((38, "Scanning %TEMP% and C:\\Windows\\Temp..."));
                    tempBytes = GetNormalTempFolders().Sum(MeasureDirectorySize);
                }

                long browserBytes = 0;
                if (opts.CleanBrowsers)
                {
                    progress?.Report((64, "Inspecting all detected browser caches..."));
                    browserBytes = GetBrowserCacheFolders(opts.Browsers).Sum(MeasureDirectorySize);
                }

                long sysBytes = 0;
                if (opts.CleanDetailedSystem)
                {
                    progress?.Report((84, "Measuring Prefetch, CrashDumps & Update caches..."));
                    sysBytes = GetDetailedSystemFolders().Sum(MeasureDirectorySize);
                }

                long shaderBytes = 0;
                if (opts.CleanShaderAndThumbnails)
                {
                    progress?.Report((95, "Checking DirectX shader & thumbnail caches..."));
                    shaderBytes = GetShaderAndThumbFolders().Sum(MeasureDirectorySize);
                }

                progress?.Report((100, "Scan complete."));
                return new ScanReport(tempBytes, browserBytes, sysBytes, shaderBytes, runningApps);
            });
        }

        public static async Task<CleanReport> ExecuteCleanAsync(CleanupOptions opts, IProgress<(int pct, string msg)>? progress = null)
        {
            int appsClosed = 0;
            if (opts.KillBackgroundApps)
            {
                progress?.Report((15, "Closing user & startup background apps safely..."));
                appsClosed = await ProcessManager.ShutdownUserAndBackgroundAppsAsync();
            }

            long totalFreed = 0;
            int totalFiles = 0;

            await Task.Run(() =>
            {
                if (opts.CleanNormalTemp)
                {
                    progress?.Report((35, "Cleaning %TEMP% & C:\\Windows\\Temp..."));
                    foreach (var folder in GetNormalTempFolders())
                    {
                        var (b, f) = CleanDirectoryContents(folder);
                        totalFreed += b;
                        totalFiles += f;
                    }
                }

                if (opts.CleanBrowsers)
                {
                    progress?.Report((55, "Cleaning all internet browser caches..."));
                    foreach (var folder in GetBrowserCacheFolders(opts.Browsers))
                    {
                        var (b, f) = CleanDirectoryContents(folder);
                        totalFreed += b;
                        totalFiles += f;
                    }
                }

                if (opts.CleanDetailedSystem)
                {
                    progress?.Report((72, "Cleaning detailed Windows system caches..."));
                    foreach (var folder in GetDetailedSystemFolders())
                    {
                        var (b, f) = CleanDirectoryContents(folder);
                        totalFreed += b;
                        totalFiles += f;
                    }
                }

                if (opts.CleanShaderAndThumbnails)
                {
                    progress?.Report((80, "Cleaning DirectX shader cache..."));
                    foreach (var folder in GetShaderAndThumbFolders())
                    {
                        var (b, f) = CleanDirectoryContents(folder);
                        totalFreed += b;
                        totalFiles += f;
                    }
                }
            });

            bool dnsFlushed = false;
            if (opts.FlushDns)
            {
                progress?.Report((86, "Flushing Windows DNS resolver cache..."));
                string ipconfigPath = Path.Combine(Environment.SystemDirectory, "ipconfig.exe");
                dnsFlushed = await RunHiddenToolAsync(ipconfigPath, "/flushdns");
            }

            bool recycleEmptied = false;
            if (opts.EmptyRecycleBin)
            {
                progress?.Report((90, "Emptying Windows Recycle Bin..."));
                recycleEmptied = await Task.Run(() =>
                {
                    uint hr = SHEmptyRecycleBin(IntPtr.Zero, null, SHERB_NOCONFIRMATION | SHERB_NOPROGRESSUI | SHERB_NOSOUND);
                    return hr == 0 || hr == 0x8000FFFF;
                });
            }

            MemoryCleanResult? memRes = null;
            if (opts.RunStandbyMemoryCleaner || opts.QuickRamTrimOnly)
            {
                progress?.Report((95, "Running Standby Memory Cleaner..."));
                memRes = await NativeMemoryEngine.CleanMemoryAsync(includeStandbyPurge: opts.RunStandbyMemoryCleaner);
            }

            progress?.Report((100, "Optimization finished."));
            return new CleanReport(totalFreed, totalFiles, appsClosed, dnsFlushed, recycleEmptied, memRes);
        }

        private static Task<bool> RunHiddenToolAsync(string exe, string args)
        {
            return Task.Run(() =>
            {
                try
                {
                    var psi = new ProcessStartInfo(exe, args)
                    {
                        CreateNoWindow = true,
                        UseShellExecute = false
                    };
                    using var proc = Process.Start(psi);
                    if (proc == null) return false;
                    if (!proc.WaitForExit(15000))
                    {
                        try { proc.Kill(); } catch { }
                        return false;
                    }
                    return proc.ExitCode == 0;
                }
                catch
                {
                    return false;
                }
            });
        }
    }
}
