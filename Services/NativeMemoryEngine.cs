using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace WinSmoothPro.Services
{
    public sealed record MemoryCleanResult(
        int ProcessesTrimmed,
        bool KernelStandbyPurged,
        ulong BytesReclaimed,
        uint RamLoadBefore,
        uint RamLoadAfter);

    /// <summary>
    /// Native Windows Standby Memory Cleaner using standard Windows APIs
    /// (EmptyWorkingSet + NtSetSystemInformation SystemMemoryListInformation).
    /// </summary>
    public static class NativeMemoryEngine
    {
        private const int SystemMemoryListInformation = 80;
        private const int MemoryEmptyWorkingSets = 2;
        private const int MemoryFlushModifiedList = 3;
        private const int MemoryPurgeStandbyList = 4;
        private const int MemoryPurgeLowPriorityStandbyList = 5;

        private const uint TOKEN_ADJUST_PRIVILEGES = 0x0020;
        private const uint TOKEN_QUERY = 0x0008;
        private const uint SE_PRIVILEGE_DISABLED = 0x00000000;
        private const uint SE_PRIVILEGE_ENABLED = 0x00000002;
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        private const uint PROCESS_SET_QUOTA = 0x0100;

        [StructLayout(LayoutKind.Sequential)]
        private struct LUID
        {
            public uint LowPart;
            public int HighPart;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct TOKEN_PRIVILEGES
        {
            public uint PrivilegeCount;
            public LUID Luid;
            public uint Attributes;
        }

        [DllImport("psapi.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool EmptyWorkingSet(IntPtr hProcess);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint dwDesiredAccess, bool bInheritHandle, int dwProcessId);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr hObject);

        [DllImport("advapi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool OpenProcessToken(IntPtr processHandle, uint desiredAccess, out IntPtr tokenHandle);

        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool LookupPrivilegeValue(string? lpSystemName, string lpName, out LUID lpLuid);

        [DllImport("advapi32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool AdjustTokenPrivileges(
            IntPtr tokenHandle,
            bool disableAllPrivileges,
            ref TOKEN_PRIVILEGES newState,
            uint bufferLength,
            IntPtr previousState,
            IntPtr returnLength);

        [DllImport("ntdll.dll")]
        private static extern int NtSetSystemInformation(
            int systemInformationClass,
            ref int systemInformation,
            int systemInformationLength);

        private static bool SetPrivilege(string privilegeName, bool enable)
        {
            using var currentProcess = Process.GetCurrentProcess();
            if (!OpenProcessToken(currentProcess.Handle, TOKEN_ADJUST_PRIVILEGES | TOKEN_QUERY, out IntPtr token))
            {
                return false;
            }

            try
            {
                if (!LookupPrivilegeValue(null, privilegeName, out LUID luid))
                {
                    return false;
                }

                var tp = new TOKEN_PRIVILEGES
                {
                    PrivilegeCount = 1,
                    Luid = luid,
                    Attributes = enable ? SE_PRIVILEGE_ENABLED : SE_PRIVILEGE_DISABLED
                };

                return AdjustTokenPrivileges(token, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero) &&
                       Marshal.GetLastWin32Error() == 0;
            }
            finally
            {
                CloseHandle(token);
            }
        }

        public static Task<MemoryCleanResult> CleanMemoryAsync(bool includeStandbyPurge)
        {
            return Task.Run(() =>
            {
                var before = SystemTelemetry.Capture();
                int trimmed = 0;
                int selfPid = Environment.ProcessId;

                foreach (var proc in Process.GetProcesses())
                {
                    try
                    {
                        if (proc.Id <= 4 || proc.Id == selfPid) continue;
                        IntPtr handle = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION | PROCESS_SET_QUOTA, false, proc.Id);
                        if (handle != IntPtr.Zero)
                        {
                            try
                            {
                                if (EmptyWorkingSet(handle)) trimmed++;
                            }
                            finally
                            {
                                CloseHandle(handle);
                            }
                        }
                    }
                    catch
                    {
                        // Skip protected or exited processes safely
                    }
                    finally
                    {
                        proc.Dispose();
                    }
                }

                bool standbyOk = false;
                if (includeStandbyPurge && SystemTelemetry.IsAdministrator())
                {
                    bool profileEnabled = false;
                    bool quotaEnabled = false;
                    try
                    {
                        profileEnabled = SetPrivilege("SeProfileSingleProcessPrivilege", enable: true);
                        quotaEnabled = SetPrivilege("SeIncreaseQuotaPrivilege", enable: true);

                        int[] commands =
                        {
                            MemoryEmptyWorkingSets,
                            MemoryFlushModifiedList,
                            MemoryPurgeLowPriorityStandbyList,
                            MemoryPurgeStandbyList
                        };

                        int succeeded = 0;
                        foreach (int cmd in commands)
                        {
                            int val = cmd;
                            if (NtSetSystemInformation(SystemMemoryListInformation, ref val, sizeof(int)) == 0)
                            {
                                succeeded++;
                            }
                        }
                        standbyOk = succeeded > 0;
                    }
                    catch
                    {
                        standbyOk = false;
                    }
                    finally
                    {
                        if (quotaEnabled)
                        {
                            SetPrivilege("SeIncreaseQuotaPrivilege", enable: false);
                        }
                        if (profileEnabled)
                        {
                            SetPrivilege("SeProfileSingleProcessPrivilege", enable: false);
                        }
                    }
                }

                var after = SystemTelemetry.Capture();
                ulong reclaimed = after.AvailableRamBytes > before.AvailableRamBytes
                    ? after.AvailableRamBytes - before.AvailableRamBytes
                    : 0;

                return new MemoryCleanResult(trimmed, standbyOk, reclaimed, before.RamLoadPercent, after.RamLoadPercent);
            });
        }
    }
}
