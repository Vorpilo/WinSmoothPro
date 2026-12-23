namespace WinSmoothPro.ViewModels;

public sealed class MainViewModel
{
    public TelemetryViewModel Telemetry { get; } = new();

    public CleanupSelectionViewModel Selection { get; } = new();

    public OperationViewModel Operation { get; } = new();

    public RelayCommand? ScanCommand { get; set; }

    public RelayCommand? CleanCommand { get; set; }

    public RelayCommand? CancelCommand { get; set; }
}
