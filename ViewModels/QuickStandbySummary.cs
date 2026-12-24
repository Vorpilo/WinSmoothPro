using WinSmoothPro.Services;

namespace WinSmoothPro.ViewModels;

public sealed record QuickStandbySummary(string Title, string Description, string Details, string LogMessage)
{
    public static QuickStandbySummary From(MemoryCleanResult result, bool isStoreEdition)
    {
        string reclaimed = SystemTelemetry.FormatBytes(result.BytesReclaimed);
        string description = result.KernelStandbyPurged
            ? "Standby Memory List and idle working sets purged cleanly."
            : isStoreEdition
                ? "Idle process working sets trimmed."
                : "Idle working sets trimmed (Administrator mode adds kernel Standby List purge).";
        string details =
            $"• Processes Trimmed: {result.ProcessesTrimmed}\n" +
            $"• RAM Load at cleanup: {result.RamLoadBefore}% -> {result.RamLoadAfter}%\n" +
            $"• Available RAM after cleanup: {SystemTelemetry.FormatBytes(result.AvailableRamAfter)}\n" +
            "• The dashboard continues showing the current live value.";
        string logMessage = $"Memory cleanup completed: {result.ProcessesTrimmed} processes trimmed, {reclaimed} available change.";

        return new QuickStandbySummary(reclaimed, description, details, logMessage);
    }
}
