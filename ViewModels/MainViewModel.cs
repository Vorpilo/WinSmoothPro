namespace WinSmoothPro.ViewModels;

public sealed class MainViewModel
{
    public TelemetryViewModel Telemetry { get; } = new();

    public CleanupSelectionViewModel Selection { get; } = new();
}
