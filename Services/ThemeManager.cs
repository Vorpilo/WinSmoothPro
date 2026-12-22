using System;
using System.IO;
using System.Windows;

namespace WinSmoothPro.Services;

public enum AppTheme
{
    Dark,
    Light
}

public static class ThemeManager
{
    private const string DarkUri = "Themes/DarkTheme.xaml";
    private const string LightUri = "Themes/LightTheme.xaml";

    private static ResourceDictionary? _activeDictionary;

    public static AppTheme CurrentTheme { get; private set; } = AppTheme.Dark;

    public static bool IsDark => CurrentTheme == AppTheme.Dark;

    public static event Action<AppTheme>? ThemeChanged;

    public static AppTheme ParseTheme(string? value) =>
        string.Equals(value?.Trim(), "Light", StringComparison.OrdinalIgnoreCase)
            ? AppTheme.Light
            : AppTheme.Dark;

    public static AppTheme LoadSavedTheme()
    {
        try
        {
            string path = GetPreferencePath();
            if (File.Exists(path))
            {
                return ParseTheme(File.ReadAllText(path));
            }
        }
        catch
        {
            // Fall back to default Dark theme if preference cannot be read.
        }

        return AppTheme.Dark;
    }

    public static void ApplyTheme(AppTheme theme, bool persist = true)
    {
        CurrentTheme = theme;

        if (Application.Current is Application app)
        {
            var next = new ResourceDictionary
            {
                Source = new Uri(theme == AppTheme.Light ? LightUri : DarkUri, UriKind.Relative)
            };

            if (_activeDictionary is not null)
            {
                app.Resources.MergedDictionaries.Remove(_activeDictionary);
            }
            else if (app.Resources.MergedDictionaries.Count > 0)
            {
                app.Resources.MergedDictionaries.RemoveAt(0);
            }

            app.Resources.MergedDictionaries.Insert(0, next);
            _activeDictionary = next;

            foreach (Window window in app.Windows)
            {
                WindowHelper.ApplyWindowTheme(window, IsDark);
            }
        }

        if (persist)
        {
            SaveThemePreference(theme);
        }

        ThemeChanged?.Invoke(theme);
    }

    public static void ToggleTheme() =>
        ApplyTheme(IsDark ? AppTheme.Light : AppTheme.Dark, persist: true);

    private static string GetPreferencePath()
    {
        string localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localApp, "WinSmoothPro", "theme.txt");
    }

    private static void SaveThemePreference(AppTheme theme)
    {
        try
        {
            string path = GetPreferencePath();
            string? dir = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllText(path, theme.ToString());
        }
        catch
        {
            // Ignore preference write failures in restricted environments.
        }
    }
}
