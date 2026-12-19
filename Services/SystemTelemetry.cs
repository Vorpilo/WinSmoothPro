using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;

namespace WinSmoothPro.Services
{
    public sealed record TelemetrySnapshot(
        ulong TotalRamBytes,
        ulong AvailableRamBytes,
        uint RamLoadPercent,
        long TotalDiskBytes,
        long FreeDiskBytes,
        double DiskUsedPercent);

    public static class SystemTelemetry
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MEMORYSTATUSEX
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

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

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
            var mem = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
            ulong totalRam = 0, availRam = 0;
            uint ramLoad = 0;

            if (GlobalMemoryStatusEx(ref mem))
            {
                totalRam = mem.ullTotalPhys;
                availRam = mem.ullAvailPhys;
                ramLoad = mem.dwMemoryLoad;
            }

            long totalDisk = 0, freeDisk = 0;
            double diskUsedPct = 0;

            try
            {
                string systemRoot = Path.GetPathRoot(Environment.SystemDirectory) ?? "C:\\";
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
                // Ignore if the system drive is temporarily inaccessible
            }

            return new TelemetrySnapshot(totalRam, availRam, ramLoad, totalDisk, freeDisk, diskUsedPct);
        }

        public static string FormatBytes(double bytes)
        {
            string[] units = { "B", "KB", "MB", "GB", "TB" };
            int idx = 0;
            while (bytes >= 1024.0 && idx < units.Length - 1)
            {
                bytes /= 1024.0;
                idx++;
            }
            return $"{bytes:0.##} {units[idx]}";
        }
    }
}
