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

    public static string BuildPrompt(CleanupOptions options, IReadOnlyList<string> runningApps)
    {
        var prompt = new StringBuilder("Review before proceeding:\n\n");
        if (options.KillBackgroundApps)
        {
            string appList = runningApps.Count > 0 ? string.Join(", ", runningApps.Take(MaxListedApps)) : "None detected";
            if (runningApps.Count > MaxListedApps)
            {
                appList += $" (+{runningApps.Count - MaxListedApps} more)";
            }

            prompt.AppendLine(CultureInfo.CurrentCulture,
                $"• Save open work: WinSmooth Pro will gracefully close {runningApps.Count} visible user app(s): {appList}.");
        }

        if (options.EmptyRecycleBin)
        {
            prompt.AppendLine("• Recycle Bin: Items in the Recycle Bin will be permanently deleted across all drives.");
        }

        if (options.CleanProtectedCaches)
        {
            prompt.AppendLine("• Prefetch & Windows Update cache: Apps may start slower for a while and updates may download again. Do not continue while Windows is updating.");
        }

        prompt.Append("\nCore Windows OS services remain protected.\nContinue with cleanup?");
        return prompt.ToString();
    }
}
