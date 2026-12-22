namespace WinSmoothPro.Services;

public static class AppInfo
{
    public static string DisplayName { get; } =
        $"WinSmooth Pro v{typeof(AppInfo).Assembly.GetName().Version!.ToString(3)}";
}
