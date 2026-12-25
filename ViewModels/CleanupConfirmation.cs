using System.Text;
using WinSmoothPro.Services;

namespace WinSmoothPro.ViewModels;

public static class CleanupConfirmation
{
    public const string ForceClosePrompt =
        "Some apps are still open. They may be asking you to save.\n\n" +
        "Save your work in them first, then choose Yes.\n\n" +
        "Yes: close them now. Anything not saved is lost.\n" +
        "No: cancel the cleanup.";

    public static bool IsRequired(CleanupOptions options) =>
        options.KillBackgroundApps || options.EmptyRecycleBin || options.CleanProtectedCaches;

    public static string BuildPrompt(CleanupOptions options)
    {
        var prompt = new StringBuilder();
        if (options.KillBackgroundApps)
        {
            prompt.AppendLine("SAVE YOUR WORK FIRST");
            prompt.AppendLine("All your apps will be closed before cleaning starts, including apps in the system tray. Downloads and running tasks will stop. Apps stay closed until you open them again.");
        }
        else
        {
            prompt.AppendLine("Review before proceeding:");
        }

        if (options.EmptyRecycleBin || options.CleanProtectedCaches)
        {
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
}
