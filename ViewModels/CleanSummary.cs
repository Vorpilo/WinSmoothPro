using System.Linq;
using WinSmoothPro.Services;

namespace WinSmoothPro.ViewModels;

public sealed record CleanSummary(string Title, string Description, string Details)
{
    public static CleanSummary From(CleanReport report)
    {
        string ramLine = report.MemoryResult is not null
            ? $"• RAM Cleanup Measurement: {SystemTelemetry.FormatBytes(report.MemoryResult.BytesReclaimed)} available change ({report.MemoryResult.RamLoadBefore}% -> {report.MemoryResult.RamLoadAfter}% at cleanup time)\n" +
              $"• RAM After Cleanup: {SystemTelemetry.FormatBytes(report.MemoryResult.AvailableRamAfter)} available; dashboard remains live"
            : "• RAM Optimization: Skipped";

        string title = report.FilesSkipped > 0 ? "Cleanup completed with warnings" : "Cleanup completed";
        string description = report.FilesSkipped > 0
            ? "Some files could not be removed because they were locked or inaccessible."
            : report.Operations.Any(op => op.Status is "Failed" or "Not done" or "Partial")
                ? "Some steps were not completed. See the list below."
                : "Selected cleanup operations completed.";
        string estimate = report.EstimatedBytes > 0 ? $"• Scan estimate: {SystemTelemetry.FormatBytes(report.EstimatedBytes)}\n" : string.Empty;
        string details =
            $"• Junk Freed: {SystemTelemetry.FormatBytes(report.TotalBytesFreed)} ({report.FilesDeleted} files)\n" +
            $"• Files Skipped: {report.FilesSkipped}\n" +
            $"• Apps Closed: {report.AppsClosed}\n" +
            $"• Apps Still Running: {(report.AppsNotClosed.Count == 0 ? "None" : string.Join(", ", report.AppsNotClosed))}\n" +
            $"{ramLine}\n" +
            $"• Recycle Bin: {(report.RecycleBinEmptied ? "Emptied" : "Not emptied")}\n" +
            estimate +
            $"• Cleanup duration: {report.Duration.TotalSeconds:0.0} seconds\n" +
            string.Join("\n", report.Operations.Select(op => $"• {op.Operation}: {op.Status} ({op.Detail})"));

        return new CleanSummary(title, description, details);
    }
}
