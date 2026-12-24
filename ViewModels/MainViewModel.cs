namespace WinSmoothPro.ViewModels;

public sealed class MainViewModel
{
    public MainViewModel()
    {
        SelectAllCommand = new RelayCommand(() => Selection.SelectAll(), () => true);
        ClearAllCommand = new RelayCommand(() => Selection.ClearAll(), () => true);
        ResetDefaultsCommand = new RelayCommand(() => Selection.ResetDefaults(), () => true);
    }

    public TelemetryViewModel Telemetry { get; } = new();

    public CleanupSelectionViewModel Selection { get; } = new();

    public OperationViewModel Operation { get; } = new();

    public RelayCommand? ScanCommand { get; set; }

    public RelayCommand? CleanCommand { get; set; }

    public RelayCommand? CancelCommand { get; set; }

    public RelayCommand SelectAllCommand { get; }

    public RelayCommand ClearAllCommand { get; }

    public RelayCommand ResetDefaultsCommand { get; }
}
