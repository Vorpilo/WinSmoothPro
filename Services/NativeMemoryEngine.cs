using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

namespace WinSmoothPro.Services;

public sealed record MemoryCleanResult(
    int ProcessesTrimmed,
    bool KernelStandbyPurged,
    ulong BytesReclaimed,
    uint RamLoadBefore,
    uint RamLoadAfter,
    ulong AvailableRamBefore,
    ulong AvailableRamAfter);

public static partial class NativeMemoryEngine
{
    private const uint ProcessQueryLimitedInformation = 0x1000;
    private const uint ProcessSetQuota = 0x0100;

    [LibraryImport("psapi.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool EmptyWorkingSet(IntPtr hProcess);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    private static partial IntPtr OpenProcess(uint dwDesiredAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, int dwProcessId);

    [LibraryImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool CloseHandle(IntPtr hObject);

#if !STORE_EDITION
    private const int SystemMemoryListInformation = 80;
    private const int MemoryEmptyWorkingSets = 2;
    private const int MemoryFlushModifiedList = 3;
    private const int MemoryPurgeStandbyList = 4;
    private const int MemoryPurgeLowPriorityStandbyList = 5;

    private const uint TokenAdjustPrivileges = 0x0020;
    private const uint TokenQuery = 0x0008;
    private const uint SePrivilegeDisabled = 0x00000000;
    private const uint SePrivilegeEnabled = 0x00000002;

    [StructLayout(LayoutKind.Sequential)]
    private struct Luid
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct TokenPrivileges
    {
        public uint PrivilegeCount;
        public Luid Luid;
        public uint Attributes;
    }

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool OpenProcessToken(IntPtr processHandle, uint desiredAccess, out IntPtr tokenHandle);

    [LibraryImport("advapi32.dll", EntryPoint = "LookupPrivilegeValueW", SetLastError = true, StringMarshalling = StringMarshalling.Utf16)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool LookupPrivilegeValue(string? lpSystemName, string lpName, out Luid lpLuid);

    [LibraryImport("advapi32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static partial bool AdjustTokenPrivileges(
        IntPtr tokenHandle,
        [MarshalAs(UnmanagedType.Bool)] bool disableAllPrivileges,
        ref TokenPrivileges newState,
        uint bufferLength,
        IntPtr previousState,
        IntPtr returnLength);

    [LibraryImport("ntdll.dll")]
    private static partial int NtSetSystemInformation(
        int systemInformationClass,
        ref int systemInformation,
        int systemInformationLength);

    private static bool SetPrivilege(string privilegeName, bool enable)
    {
        using var currentProcess = Process.GetCurrentProcess();
        if (!OpenProcessToken(currentProcess.Handle, TokenAdjustPrivileges | TokenQuery, out IntPtr token))
        {
            return false;
        }

        try
        {
            if (!LookupPrivilegeValue(null, privilegeName, out Luid luid))
            {
                return false;
            }

            var tp = new TokenPrivileges
            {
                PrivilegeCount = 1,
                Luid = luid,
                Attributes = enable ? SePrivilegeEnabled : SePrivilegeDisabled
            };

            return AdjustTokenPrivileges(token, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero) &&
                   Marshal.GetLastWin32Error() == 0;
        }
        finally
        {
            CloseHandle(token);
        }
    }
#endif

    public static Task<MemoryCleanResult> CleanMemoryAsync(bool includeStandbyPurge, CancellationToken cancellationToken = default)
    {
        return Task.Run(() =>
        {
            cancellationToken.ThrowIfCancellationRequested();

            TelemetrySnapshot before = SystemTelemetry.Capture();
            int trimmed = 0;
            int selfPid = Environment.ProcessId;

            Process[] processes = Process.GetProcesses();
            for (int i = 0; i < processes.Length; i++)
            {
                if (cancellationToken.IsCancellationRequested)
                {
                    for (int j = i; j < processes.Length; j++)
                    {
                        processes[j].Dispose();
                    }

                    cancellationToken.ThrowIfCancellationRequested();
                }

                Process proc = processes[i];
                try
                {
                    if (proc.Id <= 4 || proc.Id == selfPid)
                    {
                        continue;
                    }

                    IntPtr handle = OpenProcess(ProcessQueryLimitedInformation | ProcessSetQuota, false, proc.Id);
                    if (handle != IntPtr.Zero)
                    {
                        try
                        {
                            if (EmptyWorkingSet(handle))
                            {
                                trimmed++;
                            }
                        }
                        finally
                        {
                            CloseHandle(handle);
                        }
                    }
                }
                catch
                {
                    // Skip protected or already-exited processes.
                }
                finally
                {
                    proc.Dispose();
                }
            }

            cancellationToken.ThrowIfCancellationRequested();

            bool standbyOk = false;
            if (includeStandbyPurge && !AppRuntime.IsStoreEdition && SystemTelemetry.IsAdministrator())
            {
                standbyOk = TryPurgeKernelStandby(cancellationToken);
            }

            TelemetrySnapshot after = SystemTelemetry.Capture();
            ulong reclaimed = after.AvailableRamBytes > before.AvailableRamBytes
                ? after.AvailableRamBytes - before.AvailableRamBytes
                : 0;

            return new MemoryCleanResult(trimmed, standbyOk, reclaimed, before.RamLoadPercent, after.RamLoadPercent, before.AvailableRamBytes, after.AvailableRamBytes);
        });
    }

    private static bool TryPurgeKernelStandby(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
#if STORE_EDITION
        return false;
#else
        bool profileEnabled = false;
        bool quotaEnabled = false;
        try
        {
            profileEnabled = SetPrivilege("SeProfileSingleProcessPrivilege", enable: true);
            quotaEnabled = SetPrivilege("SeIncreaseQuotaPrivilege", enable: true);

            int[] commands =
            [
                MemoryEmptyWorkingSets,
                MemoryFlushModifiedList,
                MemoryPurgeLowPriorityStandbyList,
                MemoryPurgeStandbyList
            ];

            bool standbyPurged = false;
            foreach (int cmd in commands)
            {
                cancellationToken.ThrowIfCancellationRequested();
                int val = cmd;
                bool succeeded = NtSetSystemInformation(SystemMemoryListInformation, ref val, sizeof(int)) == 0;
                standbyPurged |= succeeded && cmd == MemoryPurgeStandbyList;
            }

            return standbyPurged;
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return false;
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
#endif
    }
}
