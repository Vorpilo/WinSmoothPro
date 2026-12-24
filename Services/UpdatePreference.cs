using System;
using System.Diagnostics;
using System.IO;

namespace WinSmoothPro.Services;

/// <summary>Stores whether the user wants an update check at startup.</summary>
public static class UpdatePreference
{
    private static string SettingsPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "WinSmoothPro", "updates.txt");

    public static bool? Load()
    {
        try
        {
            return File.Exists(SettingsPath) ? File.ReadAllText(SettingsPath).Trim() == "on" : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Could not read the update setting: {ex.Message}");
            return false;
        }
    }

    public static void Save(bool enabled)
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsPath)!);
            File.WriteAllText(SettingsPath, enabled ? "on" : "off");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"Could not save the update setting: {ex.Message}");
        }
    }
}
