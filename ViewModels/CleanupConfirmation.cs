using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using WinSmoothPro.Services;

namespace WinSmoothPro.ViewModels;

public static class CleanupConfirmation
{
    private const int MaxListedApps = 10;

    public static bool IsRequired(CleanupOptions options) =>
        options.KillBackgroundApps || options.EmptyRecycleBin || options.CleanProtectedCaches;

    public static string BuildPrompt(CleanupOptions options, UserAppList apps)
    {
        var prompt = new StringBuilder();
        if (options.KillBackgroundApps)
        {
            prompt.AppendLine("SAVE YOUR WORK FIRST");
            prompt.AppendLine("All your apps will be closed before cleaning starts, including apps in the system tray. Downloads and running tasks will stop. Apps stay closed until you open them again.");
            prompt.AppendLine();
            prompt.AppendLine(CultureInfo.CurrentCulture, $"• Open: {ListApps(apps.Open)}");
            prompt.AppendLine(CultureInfo.CurrentCulture, $"• In the background: {ListApps(apps.Background)}");
        }
        else
        {
            prompt.AppendLine("Review before proceeding:");
            prompt.AppendLine();
        }

        if (options.EmptyRecycleBin)
        {
            prompt.AppendLine("• Recycle Bin: Items in the Recycle Bin will be permanently deleted across all drives.");
        }

        if (options.CleanProtectedCaches)
        {
            prompt.AppendLine("• Prefetch & Windows Update cache: Apps may start slower for a while and updates may download again. Do not continue while Windows is updating.");
        }

        prompt.Append("\nWindows, security and driver programs keep running.\nContinue with cleanup?");
        return prompt.ToString();
    }

    public static string BuildForceClosePrompt(IReadOnlyList<string> openApps) =>
        $"These apps are still open: {ListApps(openApps)}.\n\n" +
        "They may be asking you to save. Save your work in them first, then choose Yes.\n\n" +
        "Yes: close them now. Anything not saved is lost.\n" +
        "No: cancel the cleanup.";

    private static string ListApps(IReadOnlyList<string> names)
    {
        if (names.Count == 0)
        {
            return "none";
        }

        string list = string.Join(", ", names.Take(MaxListedApps));
        return names.Count > MaxListedApps ? $"{list} (+{names.Count - MaxListedApps} more)" : list;
    }
}
