using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;

namespace WinSmoothPro.Services;

public sealed record AppCacheResult(IReadOnlyList<string> Folders, IReadOnlyList<SkippedCleanupItem> LeftAlone);

/// <summary>
/// Finds caches that apps rebuild by themselves. Folders are matched by a known layout, never by the word
/// "cache" alone: some folders with that name hold logins, chats or files needed to uninstall a program.
/// </summary>
public static class AppCacheLocator
{
    private const int AppDataDepth = 6;
    private const int DotFolderDepth = 2;

    // Rebuilt by Chrome, Edge and every app made with Electron or WebView2.
    private static readonly string[] ProfileCaches =
    [
        "Cache", "Code Cache", "GPUCache", "DawnCache", "DawnGraphiteCache", "DawnWebGPUCache", "Shared Dictionary"
    ];

    private static readonly string[] SharedCaches =
    [
        "ShaderCache", "GrShaderCache", "GraphiteDawnCache", "component_crx_cache", "extensions_crx_cache"
    ];

    // Large folders without app profiles, and folders that belong to Windows.
    private static readonly HashSet<string> SkippedNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "Temp", "Windows", "Package Cache", "Programs", "WindowsApps", "node_modules",
        "uv", "NuGet", "npm-cache", "pip", "pnpm", "go-build"
    };

    private static readonly EnumerationOptions NoLinks = new()
    {
        AttributesToSkip = FileAttributes.ReparsePoint,
        IgnoreInaccessible = true
    };

    private static readonly EnumerationOptions IncludeLinks = new()
    {
        AttributesToSkip = 0,
        IgnoreInaccessible = true,
        RecurseSubdirectories = true
    };

    /// <summary>Lists app and developer tool caches, leaving out browsers, which have their own option.</summary>
    /// <param name="browserFolders">Folders of browsers, which are cleaned separately.</param>
    /// <param name="appsWillClose">True while scanning if running tools will be closed before the cleanup.</param>
    /// <param name="cancellationToken">Stops the search.</param>
    public static AppCacheResult Find(IEnumerable<string> browserFolders, bool appsWillClose, CancellationToken cancellationToken)
    {
        string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        string roaming = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        string profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var excluded = new HashSet<string>(browserFolders, StringComparer.OrdinalIgnoreCase);

        List<string> apps =
        [
            .. FindChromiumFolders(local, AppDataDepth, excluded, cancellationToken),
            .. FindChromiumFolders(roaming, AppDataDepth, excluded, cancellationToken)
        ];
        foreach (string dotFolder in GetSubfolders(profile).Where(folder => Path.GetFileName(folder).StartsWith('.')))
        {
            apps.AddRange(FindChromiumFolders(dotFolder, DotFolderDepth, excluded, cancellationToken));
        }

        List<string> folders =
        [
            .. apps.SelectMany(app => GetChromiumCaches(app, includeSiteData: false)),
            Path.Combine(local, @"NuGet\v3-cache"),
            Path.Combine(local, @"npm-cache\_cacache"),
            Path.Combine(local, @"pip\Cache"),
            Path.Combine(local, "pnpm-cache"),
            Path.Combine(local, "go-build")
        ];

        var leftAlone = new List<SkippedCleanupItem>();
        string uvCache = Path.Combine(local, @"uv\cache");
        if (Directory.Exists(uvCache))
        {
            if (!appsWillClose && IsUvRunning(uvCache))
            {
                leftAlone.Add(new(uvCache, "In use by a running uv tool"));
            }
            else
            {
                IReadOnlyList<string> uvFolders = GetUvFolders(uvCache);
                folders.AddRange(uvFolders);
                if (uvFolders.Count == 0 && GetSubfolders(uvCache).Length > 0)
                {
                    leftAlone.Add(new(uvCache, "Built from links, so it was left alone"));
                }
            }
        }

        return new AppCacheResult(folders, leftAlone);
    }

    /// <summary>Lists the rebuildable cache folders of one Chromium-based browser or app.</summary>
    public static IEnumerable<string> GetChromiumCaches(string root, bool includeSiteData)
    {
        foreach (string name in SharedCaches)
        {
            yield return Path.Combine(root, name);
        }

        IEnumerable<string> profiles = GetSubfolders(root)
            .Where(folder => IsProfileName(Path.GetFileName(folder)))
            .Concat(GetSubfolders(Path.Combine(root, "Partitions")))
            .Prepend(root);
        foreach (string profile in profiles)
        {
            foreach (string name in ProfileCaches)
            {
                yield return Path.Combine(profile, name);
            }

            if (includeSiteData)
            {
                yield return Path.Combine(profile, @"Service Worker\CacheStorage");
            }
        }
    }

    /// <summary>Finds folders laid out like a Chromium profile store, without following links.</summary>
    public static IEnumerable<string> FindChromiumFolders(string start, int maxDepth, HashSet<string> excluded, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(excluded);
        var pending = new Stack<(string path, int depth)>();
        pending.Push((start, 1));
        while (pending.Count > 0)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var (current, depth) = pending.Pop();
            foreach (string folder in GetSubfolders(current))
            {
                if (IsSkippedName(Path.GetFileName(folder)) || excluded.Contains(folder))
                {
                    continue;
                }

                if (IsChromiumFolder(folder))
                {
                    yield return folder;
                }
                else if (depth < maxDepth)
                {
                    pending.Push((folder, depth + 1));
                }
            }
        }
    }

    /// <summary>
    /// Lists the uv cache in a safe delete order: the index before the packages it points to, so an interrupted
    /// cleanup cannot leave uv using half a package. Returns nothing if the cache is built from links.
    /// </summary>
    public static IReadOnlyList<string> GetUvFolders(string uvCache)
    {
        string[] all = [.. GetSubfolders(uvCache)];
        string[] index = [.. all.Where(folder => !IsPackageStore(folder))];
        return index.Any(ContainsLink) ? [] : [.. index, .. all.Where(IsPackageStore)];
    }

    private static bool IsPackageStore(string folder) =>
        Path.GetFileName(folder).StartsWith("archive-", StringComparison.OrdinalIgnoreCase);

    private static bool ContainsLink(string folder)
    {
        try
        {
            return new DirectoryInfo(folder).EnumerateFileSystemInfos("*", IncludeLinks)
                .Any(item => (item.Attributes & FileAttributes.ReparsePoint) != 0);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The folder changed while it was read. True means it is left alone.
            return true;
        }
    }

    private static bool IsChromiumFolder(string folder) =>
        File.Exists(Path.Combine(folder, "Local State")) &&
        (Directory.Exists(Path.Combine(folder, "Default")) ||
         Directory.Exists(Path.Combine(folder, "Code Cache")) ||
         Directory.Exists(Path.Combine(folder, "GPUCache")));

    private static bool IsProfileName(string name) =>
        name.Equals("Default", StringComparison.OrdinalIgnoreCase) ||
        name.Equals("Guest Profile", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("Profile ", StringComparison.OrdinalIgnoreCase);

    private static bool IsSkippedName(string name) =>
        SkippedNames.Contains(name) ||
        name.StartsWith("MicrosoftWindows.", StringComparison.OrdinalIgnoreCase) ||
        name.StartsWith("Microsoft.Windows", StringComparison.OrdinalIgnoreCase);

    private static string[] GetSubfolders(string path)
    {
        try
        {
            return Directory.GetDirectories(path, "*", NoLinks);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }

    private static bool IsUvRunning(string uvCache)
    {
        string prefix = uvCache + Path.DirectorySeparatorChar;
        bool running = false;
        foreach (Process process in Process.GetProcesses())
        {
            using (process)
            {
                try
                {
                    running = running ||
                        process.ProcessName.Equals("uv", StringComparison.OrdinalIgnoreCase) ||
                        process.ProcessName.Equals("uvx", StringComparison.OrdinalIgnoreCase) ||
                        process.MainModule?.FileName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) == true;
                }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
                {
                    // Protected or already-exited processes cannot be uv tools of this user.
                }
            }
        }

        return running;
    }
}
