using WinSmoothPro.Services;

namespace WinSmoothPro.ViewModels;

public sealed record ScanSummary(string Title, string Description, string Details, string LogMessage)
{
    public static ScanSummary From(ScanReport scan)
    {
        string total = SystemTelemetry.FormatBytes(scan.TotalBytes);
        string details =
            $"• Windows Temp: {SystemTelemetry.FormatBytes(scan.NormalTempBytes)}\n" +
            $"• Browser Caches: {SystemTelemetry.FormatBytes(scan.BrowserCacheBytes)}\n" +
            $"• App Caches: {SystemTelemetry.FormatBytes(scan.AppCacheBytes)}\n" +
            $"• System / Shader: {SystemTelemetry.FormatBytes(scan.DetailedSystemBytes + scan.ShaderThumbBytes)}\n" +
            $"• Visible User Apps to Close: {scan.RunningUserApps.Count}";
        string logMessage = $"Scan completed: {total} measured; {scan.RunningUserApps.Count} visible apps detected.";

        return new ScanSummary(total, "Measured reclaimable space on this PC. Nothing has been deleted yet.", details, logMessage);
    }
}
