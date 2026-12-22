using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace WinSmoothPro.Services;

public sealed record TelemetrySnapshot(
    ulong TotalRamBytes,
    ulong AvailableRamBytes,
    uint RamLoadPercent,
    long TotalDiskBytes,
    long FreeDiskBytes,
    double DiskUsedPercent,
    string DriveLabel = "C:");

public static partial class SystemTelemetry
{
    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint dwLength;
        public uint dwMemoryLoad;
        public ulong ullTotalPhys;
        public ulong ullAvailPhys;
        public ulong ullTotalPageFile;
        public ulong ullAvailPageFile;
        public ulong ullTotalVirtual;
        public ulong ullAvailVirtual;
        public ulong ullAvailExtendedVirtual;
    }

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool GlobalMemoryStatusEx(ref MemoryStatusEx lpBuffer);

    public static bool IsAdministrator()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            var principal = new WindowsPrincipal(identity);
            return principal.IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }

    public static TelemetrySnapshot Capture()
    {
        var mem = new MemoryStatusEx { dwLength = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        ulong totalRam = 0;
        ulong availRam = 0;
        uint ramLoad = 0;

        if (GlobalMemoryStatusEx(ref mem))
        {
            totalRam = mem.ullTotalPhys;
            availRam = mem.ullAvailPhys;
            ramLoad = mem.dwMemoryLoad;
        }

        long totalDisk = 0;
        long freeDisk = 0;
        double diskUsedPct = 0;
        string driveLabel = "C:";

        try
        {
            string systemRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\";
            driveLabel = systemRoot.TrimEnd('\\');
            var drive = new DriveInfo(systemRoot);
            if (drive.IsReady)
            {
                totalDisk = drive.TotalSize;
                freeDisk = drive.AvailableFreeSpace;
                if (totalDisk > 0)
                {
                    diskUsedPct = ((double)(totalDisk - freeDisk) / totalDisk) * 100.0;
                }
            }
        }
        catch
        {
            // Ignore if the system drive is temporarily unavailable.
        }

        return new TelemetrySnapshot(totalRam, availRam, ramLoad, totalDisk, freeDisk, diskUsedPct, driveLabel);
    }

    public static string FormatBytes(double bytes)
    {
        string[] units = ["B", "KB", "MB", "GB", "TB"];
        int idx = 0;
        while (bytes >= 1024.0 && idx < units.Length - 1)
        {
            bytes /= 1024.0;
            idx++;
        }

        return $"{bytes:0.##} {units[idx]}";
    }
}
