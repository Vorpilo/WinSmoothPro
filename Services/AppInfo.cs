namespace WinSmoothPro.Services;

public static class AppInfo
{
    public static string VersionTag { get; } =
        $"v{typeof(AppInfo).Assembly.GetName().Version!.ToString(3)}";

    public static string DisplayName { get; } = $"WinSmooth Pro {VersionTag}";
}
