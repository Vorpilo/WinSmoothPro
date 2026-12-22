using System;
using System.Runtime.InteropServices;

namespace WinSmoothPro.Services;

public static partial class AppRuntime
{
    private const int ErrorInsufficientBuffer = 122;

    private static readonly Lazy<bool> PackagedMsix = new(DetectPackagedMsix);

    [LibraryImport("kernel32.dll", EntryPoint = "GetCurrentPackageFullName")]
    private static partial int GetCurrentPackageFullName(ref uint packageFullNameLength, IntPtr packageFullName);

    public static bool IsStoreBuild =>
#if STORE_EDITION
        true;
#else
        false;
#endif

    public static bool IsPackagedMsix => PackagedMsix.Value;

    public static bool IsStoreEdition => IsStoreBuild || IsPackagedMsix;

    private static bool DetectPackagedMsix()
    {
        try
        {
            uint length = 0;
            return GetCurrentPackageFullName(ref length, IntPtr.Zero) == ErrorInsufficientBuffer;
        }
        catch
        {
            return false;
        }
    }
}
